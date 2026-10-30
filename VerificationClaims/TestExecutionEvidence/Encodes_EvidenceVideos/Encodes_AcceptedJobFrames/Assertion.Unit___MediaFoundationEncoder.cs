// ◆ The actual MediaFoundationEncoder on real Media Foundation, GDI+ and files: encode, decode back, container
//   timing, input refusals, the owner-thread call protocol and retirement.
using System;
using System.Collections.Immutable;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] Real provider evidence: every encode and decode runs on this host's Media Foundation (software H.264
    //   encoder, MPEG-4 sink, source reader) and GDI+ through the actual encoder; only the payload read is scripted.
    //   Held reads are the deterministic stand-in for a native call that outlives its caller's cut; the call itself is
    //   the encoder's real owner-thread call. Expected timing values are the literal observation, never recomputed.
    //   Not exercised (no deterministic stall exists for them): a caller cut that lapses while the native Open or
    //   DoFinalize itself acts, and its same-key resumption; only held payload reads stand in for a stalled call.
    public sealed class MediaFoundationEncoderUnitTest : IDisposable
    {
        private static readonly TimeSpan Generous = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(300);
        private readonly EncoderScratchSetup _setup = new EncoderScratchSetup();
        private readonly ITestOutputHelper _output;

        public MediaFoundationEncoderUnitTest(ITestOutputHelper output) { _output = output; }

        public void Dispose()
        {
            _setup.Dispose();
        }

        // [Constraint] The same frozen profile as the historical StartupFailed observation. Its actual INITIAL
        //   rejection is conclusive under the configured operation only after clean ending; a healthy DIFFERENT
        //   job must progress without inheriting the consumed observation. No rate ceiling is inferred.
        [Fact]
        public void Begin_InitialConfiguredRepresentationRejected_IsFailedWithActualCause_ThenHealthyWorkProgresses()
        {
            EncodeJob upper = _setup.Job("upper-native-cause", EncoderScratchSetup.ProductVideo(int.MaxValue), EncoderScratchSetup.Window("upper", 0, 5000000));
            IEncodeSession session;
            EncodeOutcome result = _setup.Encoder.Begin(upper, EncoderScratchSetup.Cut(Generous), CancellationToken.None, out session);
            _output.WriteLine("upper-rate Begin: " + result.Status + "; native call " + (result.NativeCall ?? "absent") + "; HRESULT " + (result.NativeHResult.HasValue ? "0x" + result.NativeHResult.Value.ToString("x8") : "absent"));
            Assert.Null(session);
            Assert.Equal("SetInputMediaType", result.NativeCall);
            Assert.Equal(unchecked((int)0xc00d36b4), result.NativeHResult);
            Assert.Equal(EncodeStatus.Failed, result.Status);
            EncodeJob healthy = _setup.Job("after-upper", EncoderScratchSetup.Window("healthy", 0, 5000000));
            EncodeOutcome started = _setup.Encoder.Begin(healthy, EncoderScratchSetup.Cut(Generous), CancellationToken.None, out session);
            Assert.Equal(EncodeStatus.Started, started.Status);
            Assert.Null(started.NativeCall);
            Assert.Null(started.NativeHResult);
            Assert.True(session.EncodeFor(TimeSpan.FromSeconds(5), EncoderScratchSetup.Cut(Generous), CancellationToken.None).AllFramesWritten);
            Assert.Equal(EncodeStatus.Finalized, session.Finalize(EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
            DecodeBackOutcome decoded = _setup.Encoder.DecodeBack(healthy.ScratchLocator, 1, EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.Equal(DecodeBackStatus.Decoded, decoded.Status);
            Assert.Equal(1, decoded.DecodedFrames);
            AssertBinding(healthy.ScratchLocator, decoded.Binding);
        }

        // [Constraint] A real file occupies the scratch directory's leaf, so managed directory provision fails.
        //   Its clean failure has no Native.Check observation. After removing that owned obstacle, work progresses.
        [Fact]
        public void Begin_ManagedDirectoryFailure_HasNoInventedNativeFact_ThenHealthyWorkProgresses()
        {
            string obstacle = Path.Combine(_setup.Root, "scratch");
            File.WriteAllText(obstacle, "case-owned directory obstacle");
            Assert.True(File.Exists(obstacle));
            EncodeJob job = _setup.Job("managed-startup", EncoderScratchSetup.Window("managed", 0, 5000000));
            IEncodeSession session;
            EncodeOutcome result = _setup.Encoder.Begin(job, EncoderScratchSetup.Cut(Generous), CancellationToken.None, out session);
            Assert.Null(session);
            Assert.Null(result.NativeCall);
            Assert.Null(result.NativeHResult);
            Assert.True(File.Exists(obstacle));
            Assert.Equal(EncodeStatus.StartupFailed, result.Status);
            File.Delete(obstacle);
            Assert.Equal(EncodeStatus.Finalized, _setup.EncodeWhole(job).Status);
        }

        // [Constraint] The actual native encoder and Protocol share System time/cut origin. The record port and
        //   subsequent terminal read are SCRIPTED; the separate Cooperation case proves durable inventory.
        [Fact]
        public void InitialRepresentationRejection_FromRealEncoder_ReachesIrrecoverableRecordCall()
        {
            var parts = new AttemptParts(TimeProvider.System, _setup.Encoder, Path.Combine(_setup.Root, "scratch"),
                EncoderScratchSetup.ProductVideo(int.MaxValue), _setup.Memory);
            JobRef job = AttemptParts.Job("exec-a", "native-rejection-record");
            parts.Accept(job);
            Assert.Equal(PendingReason.NotStarted, parts.Attempt.ProcessVideo(parts.Request(job), CancellationToken.None).Pending);
            VideoProcessingAnswer failed = parts.Attempt.ProcessVideo(parts.Request(job), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Irrecoverable, failed.Status);
            Assert.True(failed.Scratch == CleanupOutcome.Removed || failed.Scratch == CleanupOutcome.AlreadyAbsent);
            ProgressRequest[] requests = parts.Jobs.Requests();
            Assert.Equal(new[] { ProgressKind.Processing, ProgressKind.Irrecoverable }, requests.Select(value => value.Kind).ToArray());
            Assert.Same(job, requests[0].Job);
            Assert.Same(job, requests[1].Job);
            Assert.NotNull(requests[0].Opening);
            Assert.Equal(parts.Locator(job), requests[0].ScratchLocator);
            Assert.NotNull(requests[1].Failure);
            Assert.NotNull(requests[1].Failure.Observed);
            Assert.Equal(requests[1].Failure.Reason, failed.IrrecoverableReason);
            Assert.Equal(2, parts.Admission.Released().Length);

            parts.Accept(job, JobDisposition.Irrecoverable, failure: requests[1].Failure);
            Assert.Equal(VideoProcessingStatus.Irrecoverable, parts.Attempt.ProcessVideo(parts.Request(job), CancellationToken.None).Status);
            Assert.Equal(2, parts.Jobs.Requests().Length);
        }

        // [Constraint] The provider observation EncodeTimeline.Compare relies on, as literal tables of this host's real
        //   sink. Series A (0.025 s to 1.23 s) and B (sub-unit intervals down to 100 ns) at 1, 4, 10 and 30 fps;
        //   the discriminating product-profile series (4 fps 960x600) from SinkObservationsTestData: Tiny (1.5 and 2.5
        //   unit intervals, which separate per-sample rounding from cumulative flooring), Quarter (a drift of exactly
        //   minus one, then beyond it) and Jitter (300 product-like durations whose rounding error accumulates past one
        //   unit); and Jitter at 30 and 1 fps. The timescale is 1000 per fps; every table matches the rule stated at
        //   Compare. Evidence of this host only.
        [Fact]
        public void Sink_RoundsEachDurationHalfUp_AndCorrectsTheRunningDriftBeyondOneUnit()
        {
            long[] a = { 2500000, 3333333, 3333334, 1666667, 10000000, 12345678, 4999999, 250000 };
            long[] b = { 2500000, 1000, 2499, 2500, 2501, 3333333, 1, 2500000 };
            Observe("a-4", Video(320, 200, 4), a, 4000, new long[] { 1000, 1333, 1333, 667, 4000, 4938, 2000, 100 });
            Observe("a-4-product", EncoderScratchSetup.ProductVideo(), a, 4000, new long[] { 1000, 1333, 1333, 667, 4000, 4938, 2000, 100 });
            Observe("b-4-product", EncoderScratchSetup.ProductVideo(), b, 4000, new long[] { 1000, 0, 1, 1, 1, 1333, 0, 1000 });
            Observe("a-10", Video(320, 200, 10), a, 10000, new long[] { 2500, 3333, 3333, 1667, 10000, 12346, 5000, 250 });
            Observe("b-30", Video(320, 200, 30), b, 30000, new long[] { 7500, 3, 7, 8, 8, 10000, 0, 7500 });
            Observe("b-1", Video(320, 200, 1), b, 1000, new long[] { 250, 0, 0, 0, 0, 334, 0, 250 });
            Observe("tiny-4-product", EncoderScratchSetup.ProductVideo(), SinkObservationsTestData.Tiny, 4000, SinkObservationsTestData.ProductTinyObserved);
            Observe("quarter-4-product", EncoderScratchSetup.ProductVideo(), SinkObservationsTestData.Quarter, 4000, SinkObservationsTestData.ProductQuarterObserved);
            Observe("jitter-4-product", EncoderScratchSetup.ProductVideo(), SinkObservationsTestData.Jitter(), 4000, SinkObservationsTestData.ProductJitterObserved);
            Observe("jitter-30", Video(320, 200, 30), SinkObservationsTestData.Jitter(), 30000, SinkObservationsTestData.Fps30JitterObserved);
            Observe("quarter-1", Video(320, 200, 1), SinkObservationsTestData.Quarter, 1000, SinkObservationsTestData.Fps1QuarterObserved);
            Observe("jitter-1", Video(320, 200, 1), SinkObservationsTestData.Jitter(), 1000, SinkObservationsTestData.Fps1JitterObserved);
        }

        // [Constraint] The provider observation behind Compare's last-sample rule, as literal tables of this host's
        //   real sink at the product profile (4 fps 960x600, timescale 4000): a drift beyond one unit on the last
        //   sample is left uncorrected, a run-ahead of 1.5 (2500000 then 3750 x3) and a lag of 1.25 (2500000 then
        //   625 x5), while the same run-ahead on an earlier sample is corrected (one more 3750); a last sample of
        //   exactly 2.5 units is written half-up (2500000 then 6250 gives 1000, 3); and the two recorded
        //   product-shaped series (SinkObservationsTestData.ShapedLag and ShapedAhead) are written exactly as
        //   recorded. Evidence of this host only.
        [Fact]
        public void Sink_LeavesTheLastSampleUncorrected_BeyondOneUnitOfDrift_AtTheProductProfile()
        {
            Observe("ahead-last-product", EncoderScratchSetup.ProductVideo(), new long[] { 2500000, 3750, 3750, 3750 }, 4000, new long[] { 1000, 2, 2, 2 });
            Observe("lag-last-product", EncoderScratchSetup.ProductVideo(), new long[] { 2500000, 625, 625, 625, 625, 625 }, 4000, new long[] { 1000, 0, 0, 0, 0, 0 });
            Observe("half-last-product", EncoderScratchSetup.ProductVideo(), new long[] { 2500000, 6250 }, 4000, new long[] { 1000, 3 });
            Observe("ahead-earlier-product",EncoderScratchSetup.ProductVideo(), new long[] { 2500000, 3750, 3750, 3750, 3750 }, 4000, new long[] { 1000, 2, 2, 1, 2 });
            Observe("shaped-lag-product", EncoderScratchSetup.ProductVideo(), SinkObservationsTestData.ShapedLag, 4000, SinkObservationsTestData.ShapedLagObserved);
            Observe("shaped-ahead-product", EncoderScratchSetup.ProductVideo(), SinkObservationsTestData.ShapedAhead, 4000, SinkObservationsTestData.ShapedAheadObserved);
        }

        // [Constraint] Presentations are the running sum of the literal durations (the container's decode times),
        //   checked against the decoded samples as well as the durations themselves.
        private void Observe(string name, VideoSpecification video, long[] durations, long timescale, long[] duration)
        {
            var presentation = new long[duration.Length];
            for (int i = 1; i < duration.Length; i++) presentation[i] = presentation[i - 1] + duration[i - 1];
            EncodeJob job = _setup.Job("sink-" + name, video, EncoderScratchSetup.Durations(durations));
            Assert.Equal(EncodeStatus.Finalized, _setup.EncodeWhole(job).Status);
            DecodeBackOutcome decoded = _setup.Encoder.DecodeBack(job.ScratchLocator, durations.Length, EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.True(decoded.Status == DecodeBackStatus.Decoded, name + ": " + decoded.Status);
            Assert.True(durations.Length == decoded.DecodedFrames, name + ": decoded " + decoded.DecodedFrames);
            Assert.True(timescale == decoded.TimescaleHz, name + ": timescale " + decoded.TimescaleHz);
            Assert.True(duration.SequenceEqual(decoded.Samples.Select(s => s.Duration)), name + ": durations " + string.Join(",", decoded.Samples.Select(s => s.Duration)));
            Assert.True(presentation.SequenceEqual(decoded.Samples.Select(s => s.Presentation)), name + ": presentations " + string.Join(",", decoded.Samples.Select(s => s.Presentation)));
            Assert.True(TimelineVerdict.Matches == EncodeTimeline.Compare(EncodeTimeline.Represented(job.Windows), decoded), name + ": verdict");
            AssertBinding(job.ScratchLocator, decoded.Binding);
        }

        private static VideoSpecification Video(int width, int height, int fps) { return new VideoSpecification(width, height, fps, 300000, 50000000, 64, 64000000, 4); }

        // [Constraint] Decoded-image oracle at 320x240 (unpadded NV12) on white frames. Regions and thresholds sit
        //   midway between white (Y 235, U = V = 128) and each drawn colour: red band (V near 212) in chroma row 2,
        //   below the 4-pixel border; blue band (U near 194) in chroma row 117; amber border (U near 40) in chroma
        //   columns 0-1 away from the bands; the striped Gap card (Y 57-77) and the near-black Between card (Y near
        //   33) in the centre; the magenta unestablished-boundary band (V near 199, where blue is near 91) in chroma
        //   row 117. Expected18 rows are literal input-coordinate union: sample0 is the plain-frame control; w1's
        //   known Missing starts at1.2s and ends inclusively at1.5000000s, so its last affected unit ends at1.5000001s.
        //   The overlap9.5..10s is rendered once with both memberships;10s splits when w4 leaves. The uncertain50ms
        //   separation before w6 has no invented duration; w6 and its touch with w8 disclose magenta. Although w8
        //   is recorded after w7, its11.55..12s coordinates precede the12..13s Between and w7 at13s. Cyan is absent
        //   from all18 original samples. A second literal equal-tick white/red pair must render recorded-last red
        //   with cyan selection uncertainty, without inventing a temporal boundary or inferred chronology.
        [Fact]
        public void Disclosures_CardsBorderMissingWindowAndUnestablishedBands_AreVisibleOnTheDecodedSamples()
        {
            const int Width = 320, Height = 240;
            EvidenceReference white = _setup.Image("white", Width, Height, Color.White);
            var known = ImmutableArray.Create(EncoderScratchSetup.Missing("known", 12000000, 15000000, true));
            var unestablished = ImmutableArray.Create(EncoderScratchSetup.Missing("unestablished", 40000000, 60000000, false));
            JobWindow first = EncoderScratchSetup.Window("w1", 0, 30000000, known, EncoderScratchSetup.Frame(white, 0, false), EncoderScratchSetup.Frame(white, 10000000, false), EncoderScratchSetup.Frame(white, 20000000, true));
            JobWindow second = EncoderScratchSetup.Window("w2", 45000000, 60000000, unestablished, EncoderScratchSetup.Frame(white, 50000000, false));
            JobWindow third = EncoderScratchSetup.Window("w3", 70000000, 80000000, default(ImmutableArray<EvidenceGap>), EncoderScratchSetup.Frame(white, 70000000, false));
            JobWindow fourth = EncoderScratchSetup.Window("w4", 90000000, 100000000, ImmutableArray<EvidenceGap>.Empty);
            JobWindow fifth = EncoderScratchSetup.Window("w5", 95000000, 105000000, ImmutableArray<EvidenceGap>.Empty, EncoderScratchSetup.Frame(white, 95000000, false));
            JobWindow sixth = EncoderScratchSetup.WindowWithPrecision("w6", 105500000, 115500000, 1000000, EncoderScratchSetup.Frame(white, 105500000, false));
            JobWindow seventh = EncoderScratchSetup.Window("w7", 130000000, 140000000, EncoderScratchSetup.Frame(white, 130000000, false));
            JobWindow eighth = EncoderScratchSetup.Window("w8", 115500000, 120000000, EncoderScratchSetup.Frame(white, 115500000, false));
            EncodeJob job = _setup.Job("disclosures", new VideoSpecification(Width, Height, 4, 1500000, 50000000, 64, 64000000, 4), first, second, third, fourth, fifth, sixth, seventh, eighth);
            Assert.Equal(EncodeStatus.Finalized, _setup.EncodeWhole(job).Status);
            ImmutableArray<TimelineInterval> represented = EncodeTimeline.Represented(job.Windows);
            DecodeBackOutcome decoded = _setup.Encoder.DecodeBack(job.ScratchLocator, 18, EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(represented, decoded));
            Assert.Equal(4000, decoded.TimescaleHz);
            Assert.Equal(new long[] { 4000, 800, 1200, 2000, 4000, 6000, 2000, 4000, 4000, 4000, 4000, 2000, 2000, 2000, 4000, 1800, 4000, 4000 }, decoded.Samples.Select(s => s.Duration).ToArray());

            // The real reader acquires a sample, then this deliberately wrong expected shape rejects it. Its
            //   primary must survive cleanup; the following full healthy read uses a fresh reader/context pair.
            InvalidOperationException wrongShape = Assert.Throws<InvalidOperationException>(() =>
                DecodedPlanesSetup.Frames(job.ScratchLocator, Width + 2, Height, 1));
            Assert.Contains("not the unpadded", wrongShape.Message);
            System.Collections.Generic.List<byte[]> frames = DecodedPlanesSetup.Frames(job.ScratchLocator, Width, Height, 19);
            Assert.Equal(18, frames.Count);
            bool[] between = { false, false, false, false, false, true, false, false, true, false, true, false, false, false, false, false, true, false };
            bool[] card = { false, false, false, false, false, false, true, false, false, false, false, true, false, false, false, false, false, false };
            bool[] held = { false, false, false, false, true, false, false, false, false, false, false, false, false, false, false, false, false, false };
            bool[] red = { false, false, true, false, false, false, true, true, false, true, false, false, false, false, false, false, false, false };
            bool[] blue = { false, false, false, false, false, false, true, false, false, true, false, true, true, true, false, false, false, true };
            bool[] uncertain = { false, false, false, false, false, false, false, false, false, false, false, false, false, false, true, true, false, false };
            for (int i = 0; i < frames.Count; i++)
            {
                byte[] f = frames[i];
                double centre = DecodedPlanesSetup.Luma(f, Width, 120, 200, 100, 140);
                double border = DecodedPlanesSetup.Chroma(f, Width, Height, 0, 0, 2, 20, 100);
                double top = DecodedPlanesSetup.Chroma(f, Width, Height, 1, 10, 150, 2, 3);
                double choice = DecodedPlanesSetup.Chroma(f, Width, Height, 1, 10, 150, 4, 5);
                double bottom = DecodedPlanesSetup.Chroma(f, Width, Height, 0, 10, 150, 117, 118);
                double bottomV = DecodedPlanesSetup.Chroma(f, Width, Height, 1, 10, 150, 117, 118);
                string seen = "sample " + i + ": centreY=" + centre + " borderU=" + border + " topV=" + top + " bottomU=" + bottom + " bottomV=" + bottomV;
                Assert.True(between[i] == centre < 45, seen + " (between)");
                Assert.True(card[i] == (centre >= 45 && centre < 150), seen + " (card)");
                Assert.True(held[i] == border < 90, seen + " (held)");
                Assert.True(red[i] == top > 170, seen + " (missing)");
                Assert.True(blue[i] == (bottom > 160 && bottomV < 128), seen + " (window)");
                Assert.True(uncertain[i] == bottomV > 150, seen + " (unestablished boundary)");
                Assert.True(choice >= 100, seen + " (no unestablished image selection)");
            }

            EvidenceReference choiceRed = _setup.Image("choice-red", Width, Height, Color.Red);
            EncodeJob tied = _setup.Job("equal-tick-choice", new VideoSpecification(Width, Height, 4, 1500000, 50000000, 64, 64000000, 4),
                EncoderScratchSetup.Window("choice", 0, 10000000, EncoderScratchSetup.Frame(white, 0, false), EncoderScratchSetup.Frame(choiceRed, 0, false)));
            Assert.Equal(EncodeStatus.Finalized, _setup.EncodeWhole(tied).Status);
            DecodeBackOutcome choiceDecoded = _setup.Encoder.DecodeBack(tied.ScratchLocator, 1, EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.Equal(DecodeBackStatus.Decoded, choiceDecoded.Status);
            Assert.Equal(1, choiceDecoded.DecodedFrames);
            byte[] choiceFrame = Assert.Single(DecodedPlanesSetup.Frames(tied.ScratchLocator, Width, Height, 2));
            Assert.True(DecodedPlanesSetup.Chroma(choiceFrame, Width, Height, 0, 60, 100, 50, 70) < 120, "recorded-last source-red centre U");
            Assert.True(DecodedPlanesSetup.Chroma(choiceFrame, Width, Height, 1, 60, 100, 50, 70) > 180, "recorded-last source-red centre V");
            Assert.True(DecodedPlanesSetup.Chroma(choiceFrame, Width, Height, 0, 10, 150, 4, 5) > 130, "cyan selection band U");
            Assert.True(DecodedPlanesSetup.Chroma(choiceFrame, Width, Height, 1, 10, 150, 4, 5) < 100, "cyan selection band V");
            Assert.True(DecodedPlanesSetup.Chroma(choiceFrame, Width, Height, 0, 10, 150, 117, 118) < 120, "selection uncertainty does not invent a timing/membership band");
        }

        // [Constraint] Independent union oracle on the real file: distinct windows w1 0.10..0.60 s (red at 0.10 s,
        //   green at 0.50 s) and w2 0.25..0.50 s (blue at 0.30 s) decode to exactly four samples of 600, 200, 800 and
        //   400 units at 4000 Hz from zero, 2000 units (0.5 s) in all, never 3000 (0.75 s, the per-window sum). The
        //   centre of each decoded sample is red, red, blue, green (BT.601: red V near 240, blue U near 240, green U
        //   and V near 90 and 80). These literals are written out, not derived from EncodeTimeline.
        [Fact]
        public void Union_DistinctOverlappingWindows_DecodeToHalfASecondOfFourSamples_NotThreeQuarters()
        {
            const int Width = 320, Height = 240;
            EvidenceReference red = _setup.Image("union-red", Width, Height, Color.Red);
            EvidenceReference blue = _setup.Image("union-blue", Width, Height, Color.Blue);
            EvidenceReference green = _setup.Image("union-green", Width, Height, Color.Green);
            JobWindow first = EncoderScratchSetup.Window("w1", 1000000, 6000000, EncoderScratchSetup.Frame(red, 1000000, false), EncoderScratchSetup.Frame(green, 5000000, false));
            JobWindow second = EncoderScratchSetup.Window("w2", 2500000, 5000000, EncoderScratchSetup.Frame(blue, 3000000, false));
            EncodeJob job = _setup.Job("union", new VideoSpecification(Width, Height, 4, 1500000, 50000000, 64, 64000000, 4), first, second);
            Assert.Equal(EncodeStatus.Finalized, _setup.EncodeWhole(job).Status);
            DecodeBackOutcome decoded = _setup.Encoder.DecodeBack(job.ScratchLocator, 4, EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.Equal(DecodeBackStatus.Decoded, decoded.Status);
            Assert.Equal(4, decoded.DecodedFrames);
            Assert.Equal(4000, decoded.TimescaleHz);
            Assert.Equal(new long[] { 0, 600, 800, 1600 }, decoded.Samples.Select(s => s.Presentation).ToArray());
            Assert.Equal(new long[] { 600, 200, 800, 400 }, decoded.Samples.Select(s => s.Duration).ToArray());
            Assert.Equal(2000, decoded.Samples.Sum(s => s.Duration));

            System.Collections.Generic.List<byte[]> frames = DecodedPlanesSetup.Frames(job.ScratchLocator, Width, Height, 5);
            Assert.Equal(4, frames.Count);
            string[] expected = { "red", "red", "blue", "green" };
            for (int i = 0; i < frames.Count; i++)
            {
                double u = DecodedPlanesSetup.Chroma(frames[i], Width, Height, 0, 60, 100, 50, 70);
                double v = DecodedPlanesSetup.Chroma(frames[i], Width, Height, 1, 60, 100, 50, 70);
                string seen = "sample " + i + " expected " + expected[i] + ": centreU=" + u + " centreV=" + v;
                _output.WriteLine(seen);
                if (expected[i] == "red") Assert.True(v > 180 && u < 120, seen);
                else if (expected[i] == "blue") Assert.True(u > 180 && v < 128, seen);
                else Assert.True(u < 110 && v < 110, seen);
            }
        }

        [Fact]
        public void Encode_RealJpegFramesHeldAndGap_FinalizesAndDecodesBack_EveryReadUsesTheJobsBindingAndItems()
        {
            EvidenceReference red = _setup.Image("red", 320, 200, Color.Red);
            EvidenceReference wide = _setup.Image("wide", 640, 300, Color.Green);
            EvidenceReference small = _setup.Image("small", 160, 120, Color.Blue);
            _setup.Evidence.ChunkBytes = 700;
            JobWindow first = EncoderScratchSetup.Window("w1", 1000000, 9000000, EncoderScratchSetup.Frame(red, 2000000, false), EncoderScratchSetup.Frame(wide, 4500000, false), EncoderScratchSetup.Frame(red, 6000000, true));
            JobWindow second = EncoderScratchSetup.Window("w2", 20000000, 26000000, EncoderScratchSetup.Frame(small, 20000000, false));
            EncodeJob job = _setup.Job("frames", first, second);
            Assert.Equal(EncodeStatus.Finalized, _setup.EncodeWhole(job).Status);
            ImmutableArray<TimelineInterval> represented = EncodeTimeline.Represented(job.Windows);
            Assert.Equal(6, represented.Length);
            Assert.Equal(TimelineSegment.Between, represented[4].Segment);
            DecodeBackOutcome decoded = _setup.Encoder.DecodeBack(job.ScratchLocator, represented.Length, EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.Equal(DecodeBackStatus.Decoded, decoded.Status);
            Assert.Equal(6, decoded.DecodedFrames);
            Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(represented, decoded));
            AssertBinding(job.ScratchLocator, decoded.Binding);

            PayloadRequest[] requests = _setup.Evidence.Requests();
            Assert.NotEmpty(requests);
            Assert.All(requests, r => Assert.Same(job.Binding, r.Binding));
            Assert.All(requests, r => Assert.Contains(r.Item.ItemId, new[] { "red", "wide", "small" }));
            Assert.True(requests.Count(r => r.Item.ItemId == "wide") >= 2, "the wide frame was read in more than one chunk");
            foreach (string item in new[] { "red", "wide", "small" })
            {
                long expected = 0;
                foreach (PayloadRequest r in requests.Where(r => r.Item.ItemId == item))
                {
                    if (r.Offset == 0) expected = 0;
                    Assert.Equal(expected, r.Offset);
                    expected = Math.Min(r.Item.Length, expected + 700);
                }
            }
        }

        [Fact]
        public void DecodeBack_TooFewExpected_IsExcessSamples_GarbageIsUndecodable_AbsentOrForeignIsUnavailable()
        {
            // Three distinct half-second spans: membership changes at both joins, so literal three samples remain
            // after overlap removal. The finite healthy read establishes this same file before the too-small read.
            EncodeJob job = _setup.Job("excess", EncoderScratchSetup.Window("a", 0, 5000000), EncoderScratchSetup.Window("b", 5000000, 10000000), EncoderScratchSetup.Window("c", 10000000, 15000000));
            Assert.Equal(EncodeStatus.Finalized, _setup.EncodeWhole(job).Status);
            DecodeBackOutcome healthy = _setup.Encoder.DecodeBack(job.ScratchLocator, 3, EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.Equal(DecodeBackStatus.Decoded, healthy.Status);
            Assert.Equal(3, healthy.DecodedFrames);
            Assert.Equal(4000, healthy.TimescaleHz);
            Assert.Equal(new long[] { 2000, 2000, 2000 }, healthy.Samples.Select(s => s.Duration).ToArray());
            AssertBinding(job.ScratchLocator, healthy.Binding);
            DecodeBackOutcome excess = _setup.Encoder.DecodeBack(job.ScratchLocator, 2, EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.Equal(DecodeBackStatus.ExcessSamples, excess.Status);
            Assert.Equal(TimelineVerdict.ExcessSamples, EncodeTimeline.Compare(EncodeTimeline.Represented(job.Windows), excess));

            string garbage = _setup.Locator("garbage");
            Directory.CreateDirectory(Path.GetDirectoryName(garbage));
            File.WriteAllBytes(garbage, new byte[] { 0, 0, 0, 16, (byte)'f', (byte)'t', (byte)'y', (byte)'p', 1, 2, 3, 4, 5, 6, 7, 8 });
            Assert.Equal(DecodeBackStatus.Undecodable, _setup.Encoder.DecodeBack(garbage, 1, EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
            Assert.Equal(DecodeBackStatus.Unavailable, _setup.Encoder.DecodeBack(_setup.Locator("absent"), 1, EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
            string outside = Path.Combine(_setup.Root, "outside.mp4");
            File.Copy(job.ScratchLocator, outside);
            Assert.Equal(DecodeBackStatus.Unavailable, _setup.Encoder.DecodeBack(outside, 3, EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
        }

        [Fact]
        public void DecodeBack_TheLiveSessionsOwnFile_IsBusy_AndTheExpectedCountIsBoundedNotTrusted()
        {
            EncodeJob finished = _setup.Job("finished", EncoderScratchSetup.Window("a", 0, 5000000), EncoderScratchSetup.Window("b", 5000000, 10000000));
            Assert.Equal(EncodeStatus.Finalized, _setup.EncodeWhole(finished).Status);
            EncodeJob live = _setup.Job("live", EncoderScratchSetup.Window("a", 0, 5000000));
            IEncodeSession session;
            Assert.Equal(EncodeStatus.Started, _setup.Encoder.Begin(live, EncoderScratchSetup.Cut(Generous), CancellationToken.None, out session).Status);
            Assert.Equal(DecodeBackStatus.Busy, _setup.Encoder.DecodeBack(live.ScratchLocator, 1, EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
            Assert.Equal(DecodeBackStatus.Unavailable, _setup.Encoder.DecodeBack(finished.ScratchLocator, int.MaxValue, EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
            // A syntactically valid huge count cannot fit the actual finite TEST memory profile. It is capacity
            // pressure, not the healthy corpus; an adequate finite upper bound must still report the actual two.
            Assert.Equal(DecodeBackStatus.Busy, _setup.Encoder.DecodeBack(finished.ScratchLocator, int.MaxValue - 1, EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
            DecodeBackOutcome bounded = _setup.Encoder.DecodeBack(finished.ScratchLocator, 3, EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.Equal(DecodeBackStatus.Decoded, bounded.Status);
            Assert.Equal(2, bounded.DecodedFrames);
            Assert.Equal(2, bounded.Samples.Length);
            Assert.Equal(4000, bounded.TimescaleHz);
            Assert.Equal(new long[] { 2000, 2000 }, bounded.Samples.Select(s => s.Duration).ToArray());
            AssertBinding(finished.ScratchLocator, bounded.Binding);
            Assert.Equal(EncodeStatus.Abandoned, session.Abandon(EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
            Assert.Equal(DecodeBackStatus.Undecodable, _setup.Encoder.DecodeBack(live.ScratchLocator, 1, EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
        }

        // [Constraint] Execution spelling aliases in either key component recover the same idle native session.
        //   Every other key component varies alone with locator/profile/windows fixed and remains Busy. The
        //   recovered session itself encodes/finalizes/decodes; abandonment of a fresh session and next-job
        //   progression remain independently required.
        [Fact]
        public void Begin_RetriedForTheSameJob_RecoversTheIdleSession_AnotherJobWaits_ThenProgressesAfterItEnds()
        {
            EncodeJob owner = _setup.Job("owner", EncoderScratchSetup.Window("a", 0, 5000000));
            EncodeJob next = _setup.Job("next", EncoderScratchSetup.Window("a", 0, 5000000));
            IEncodeSession first, retried, other;
            Assert.Equal(EncodeStatus.Started, _setup.Encoder.Begin(owner, EncoderScratchSetup.Cut(Generous), CancellationToken.None, out first).Status);
            Assert.Equal(EncodeStatus.Started, _setup.Encoder.Begin(owner, EncoderScratchSetup.Cut(Generous), CancellationToken.None, out retried).Status);
            Assert.Same(first, retried);
            var aliasBinding = new ExecutionBinding(owner.Binding.Root, owner.Binding.ExecutionId.ToUpperInvariant(), owner.Binding.ActivationId);
            var aliasJob = new JobRef(owner.Job.ExecutionId.ToUpperInvariant(), owner.Job.JobId, owner.Job.TriggerId, owner.Job.AcceptedRevision);
            var aliases = new[]
            {
                new EncodeJob(aliasBinding, owner.Job, owner.Windows, owner.Specification, owner.Capture, owner.ScratchLocator),
                new EncodeJob(owner.Binding, aliasJob, owner.Windows, owner.Specification, owner.Capture, owner.ScratchLocator),
                new EncodeJob(aliasBinding, aliasJob, owner.Windows, owner.Specification, owner.Capture, owner.ScratchLocator),
            };
            foreach (EncodeJob alias in aliases)
            {
                Assert.Equal(EncodeStatus.Started, _setup.Encoder.Begin(alias, EncoderScratchSetup.Cut(Generous), CancellationToken.None, out retried).Status);
                Assert.Same(first, retried);
            }
            var neighbors = new[]
            {
                new EncodeJob(new ExecutionBinding(new StorageRoot(owner.Binding.Root.Identity.ToUpperInvariant()), owner.Binding.ExecutionId, owner.Binding.ActivationId), owner.Job, owner.Windows, owner.Specification, owner.Capture, owner.ScratchLocator),
                new EncodeJob(new ExecutionBinding(owner.Binding.Root, owner.Binding.ExecutionId, owner.Binding.ActivationId.ToUpperInvariant()), owner.Job, owner.Windows, owner.Specification, owner.Capture, owner.ScratchLocator),
                new EncodeJob(owner.Binding, new JobRef(owner.Job.ExecutionId, owner.Job.JobId.ToUpperInvariant(), owner.Job.TriggerId, owner.Job.AcceptedRevision), owner.Windows, owner.Specification, owner.Capture, owner.ScratchLocator),
                new EncodeJob(owner.Binding, new JobRef(owner.Job.ExecutionId, owner.Job.JobId, owner.Job.TriggerId.ToUpperInvariant(), owner.Job.AcceptedRevision), owner.Windows, owner.Specification, owner.Capture, owner.ScratchLocator),
                new EncodeJob(owner.Binding, new JobRef(owner.Job.ExecutionId, owner.Job.JobId, owner.Job.TriggerId, owner.Job.AcceptedRevision + 1), owner.Windows, owner.Specification, owner.Capture, owner.ScratchLocator),
            };
            foreach (EncodeJob neighbor in neighbors)
            {
                Assert.Equal(EncodeStatus.Busy, _setup.Encoder.Begin(neighbor, EncoderScratchSetup.Cut(Short), CancellationToken.None, out other).Status);
                Assert.Null(other);
            }
            Assert.Equal(EncodeStatus.Busy, _setup.Encoder.Begin(next, EncoderScratchSetup.Cut(Short), CancellationToken.None, out other).Status);
            Assert.Null(other);
            EncodeSlice encoded = retried.EncodeFor(TimeSpan.FromSeconds(5), EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.Equal(EncodeStatus.Started, encoded.Status);
            Assert.True(encoded.AllFramesWritten);
            Assert.Equal(EncodeStatus.Finalized, retried.Finalize(EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
            DecodeBackOutcome decoded = _setup.Encoder.DecodeBack(owner.ScratchLocator, 1, EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.Equal(DecodeBackStatus.Decoded, decoded.Status);
            Assert.Equal(1, decoded.DecodedFrames);
            DecodedSample gap = Assert.Single(decoded.Samples);
            Assert.Equal(0, gap.Presentation);
            Assert.Equal(decoded.TimescaleHz, gap.Duration * 2);
            AssertBinding(owner.ScratchLocator, decoded.Binding);
            string retained = Path.Combine(_setup.Root, "alias-recovered.mp4");
            File.Copy(owner.ScratchLocator, retained);
            AssertBinding(retained, decoded.Binding);
            _output.WriteLine("same alias-recovered session retained at " + retained + "; frames " + decoded.DecodedFrames + "; length " + decoded.Binding.Length + "; sha256 " + decoded.Binding.Sha256);
            Assert.Equal(EncodeStatus.Started, _setup.Encoder.Begin(owner, EncoderScratchSetup.Cut(Generous), CancellationToken.None, out retried).Status);
            Assert.Equal(EncodeStatus.Abandoned, retried.Abandon(EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
            Assert.Equal(EncodeStatus.Abandoned, retried.Abandon(EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
            Assert.Equal(EncodeStatus.Finalized, _setup.EncodeWhole(next).Status);
            Assert.Equal(EncodeStatus.Finalized, _setup.EncodeWhole(owner).Status);
        }

        // [Constraint] Controlled time: the read itself moves the clock past the caller's cut, so the slice body has
        //   run (its read happened) when the caller decides; that late reply is Unfinished, never Expired.
        [Fact]
        public void LateReply_AfterTheBodyRan_IsUnfinishedNeverExpired_AndTheSameSessionContinues()
        {
            var clock = new ManualClock();
            var encoder = EncoderMemorySetup.Encoder(Path.Combine(_setup.Root, "scratch"), _setup.Evidence, clock);
            EncoderRetirement retired;
            try
            {
                EvidenceReference white = _setup.Image("white", 320, 200, Color.White);
                EncodeJob job = _setup.Job("late", EncoderScratchSetup.Window("w", 0, 5000000, EncoderScratchSetup.Frame(white, 0, false)));
                IEncodeSession session;
                Assert.Equal(EncodeStatus.Started, encoder.Begin(job, new Mega.SharedPrimitives.Calculates_MonotonicCuts.MonotonicCut(clock.GetTimestamp(), Generous), CancellationToken.None, out session).Status);
                int reads = _setup.Evidence.Requests().Length;
                _setup.Evidence.OnRead = () => clock.Advance(TimeSpan.FromHours(1));
                EncodeSlice late = session.EncodeFor(TimeSpan.FromSeconds(5), new Mega.SharedPrimitives.Calculates_MonotonicCuts.MonotonicCut(clock.GetTimestamp(), Generous), CancellationToken.None);
                Assert.Equal(EncodeStatus.Unfinished, late.Status);
                Assert.Equal(0, late.FramesWritten);
                Assert.True(_setup.Evidence.Requests().Length > reads, "the body's read happened before the late reply");
                _setup.Evidence.OnRead = null;
                EncodeSlice next = session.EncodeFor(TimeSpan.FromSeconds(5), new Mega.SharedPrimitives.Calculates_MonotonicCuts.MonotonicCut(clock.GetTimestamp(), Generous), CancellationToken.None);
                Assert.Equal(EncodeStatus.Started, next.Status);
                Assert.True(next.AllFramesWritten);
                Assert.Equal(EncodeStatus.Finalized, session.Finalize(new Mega.SharedPrimitives.Calculates_MonotonicCuts.MonotonicCut(clock.GetTimestamp(), Generous), CancellationToken.None).Status);
            }
            finally
            {
                _setup.Evidence.OnRead = null;
                retired = encoder.Retire(new Mega.SharedPrimitives.Calculates_MonotonicCuts.MonotonicCut(clock.GetTimestamp(), Generous), CancellationToken.None);
            }
            Assert.Equal(EncoderRetirementStatus.Retired, retired.Status);
        }

        // [Constraint] The bounds are the job's frozen CaptureTerms: one frame exactly at MaxJpegBytes and at
        //   FrameWidth x FrameHeight encodes; one byte, column or row over is Failed (a length over the bound before
        //   any read of it), and a second valid profile admits what the first refuses.
        [Fact]
        public void FrozenCaptureBounds_AtTheLimitEncode_OneOverIsRefusedBeforeDecode_AnotherProfileAdmitsIt()
        {
            EvidenceReference exact = _setup.Image("exact", 320, 200, Color.White);
            EvidenceReference wider = _setup.Image("wider", 321, 200, Color.White);
            EvidenceReference taller = _setup.Image("taller", 320, 201, Color.White);
            EvidenceReference large = _setup.Image("large", 640, 400, Color.White);
            CaptureTerms tight = EncoderScratchSetup.Capture(320, 200, exact.Length);
            CaptureTerms roomy = EncoderScratchSetup.Capture(320, 200, Math.Max(wider.Length, Math.Max(taller.Length, large.Length)) + 1);
            CaptureTerms other = EncoderScratchSetup.Capture(640, 400, large.Length);

            Assert.Equal(EncodeStatus.Finalized, FrameUnder("at-limit", tight, exact).Status);
            int reads = _setup.Evidence.Requests().Length;
            EncodeOutcome overBytes = FrameUnder("over-bytes", EncoderScratchSetup.Capture(320, 200, exact.Length - 1), exact);
            Assert.Equal(EncodeStatus.Failed, overBytes.Status);
            Assert.Contains("MaxJpegBytes", overBytes.Failure);
            Assert.Equal(reads, _setup.Evidence.Requests().Length);
            EncodeOutcome overWidth = FrameUnder("over-width", roomy, wider);
            Assert.Equal(EncodeStatus.Failed, overWidth.Status);
            Assert.Contains("frozen frame size", overWidth.Failure);
            EncodeOutcome overHeight = FrameUnder("over-height", roomy, taller);
            Assert.Equal(EncodeStatus.Failed, overHeight.Status);
            Assert.Contains("frozen frame size", overHeight.Failure);
            Assert.Equal(EncodeStatus.Failed, FrameUnder("large-under-tight", roomy, large).Status);

            Assert.Equal(EncodeStatus.Finalized, FrameUnder("large-under-other", other, large).Status);
            Assert.Equal(EncodeStatus.Finalized, FrameUnder("wider-under-other", EncoderScratchSetup.Capture(640, 400, wider.Length), wider).Status);
        }

        // [Constraint] One frame under `capture`: the session's final outcome (Finalized after every interval, or the
        //   Failed outcome the first slice ended with).
        private EncodeOutcome FrameUnder(string name, CaptureTerms capture, EvidenceReference item)
        {
            EncodeJob job = _setup.Job("bound-" + name, EncoderScratchSetup.Video(), capture, EncoderScratchSetup.Window("w", 0, 5000000, EncoderScratchSetup.Frame(item, 0, false)));
            IEncodeSession session;
            Assert.Equal(EncodeStatus.Started, _setup.Encoder.Begin(job, EncoderScratchSetup.Cut(Generous), CancellationToken.None, out session).Status);
            EncodeSlice slice = session.EncodeFor(TimeSpan.FromSeconds(5), EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.True(slice.Status == EncodeStatus.Started || slice.Status == EncodeStatus.Failed, name + " answered " + slice.Status);
            return session.Finalize(EncoderScratchSetup.Cut(Generous), CancellationToken.None);
        }

        [Fact]
        public void Begin_ForeignBindingFrameOrLocatorOrUnencodableSize_FailsBeforeAnyReadOrFile()
        {
            EvidenceReference red = _setup.Image("red", 320, 200, Color.Red);
            JobWindow window = EncoderScratchSetup.Window("w1", 0, 5000000, EncoderScratchSetup.Frame(red, 0, false));
            EncodeJob healthy = _setup.Job("healthy", window);
            var foreignBinding = new ExecutionBinding(_setup.Binding.Root, "exec-other", _setup.Binding.ActivationId);
            var foreignItem = new EvidenceReference("exec-other", "red", 1, "g1", red.Length, red.Sha256);
            JobWindow foreignFrame = EncoderScratchSetup.Window("w1", 0, 5000000, EncoderScratchSetup.Frame(foreignItem, 0, false));
            EncodeJob[] refused =
            {
                new EncodeJob(foreignBinding, healthy.Job, healthy.Windows, healthy.Specification, healthy.Capture, healthy.ScratchLocator),
                new EncodeJob(null, healthy.Job, healthy.Windows, healthy.Specification, healthy.Capture, healthy.ScratchLocator),
                new EncodeJob(healthy.Binding, healthy.Job, ImmutableArray.Create(foreignFrame), healthy.Specification, healthy.Capture, healthy.ScratchLocator),
                new EncodeJob(healthy.Binding, healthy.Job, healthy.Windows, healthy.Specification, healthy.Capture, Path.Combine(_setup.Root, "outside.mp4")),
                new EncodeJob(healthy.Binding, healthy.Job, healthy.Windows, healthy.Specification, healthy.Capture, Path.Combine(_setup.Root, "scratch")),
                new EncodeJob(healthy.Binding, healthy.Job, healthy.Windows, new Mega.TestExecutionEvidence.Resolves_EvidenceSettings.VideoSpecification(321, 200, 4, 300000, 50000000, 64, 64000000, 4), healthy.Capture, healthy.ScratchLocator),
                new EncodeJob(healthy.Binding, healthy.Job, ImmutableArray.Create(EncoderScratchSetup.Window("bad", 500, 100)), healthy.Specification, healthy.Capture, healthy.ScratchLocator),
                new EncodeJob(healthy.Binding, healthy.Job, healthy.Windows, healthy.Specification, null, healthy.ScratchLocator),
                new EncodeJob(healthy.Binding, healthy.Job, healthy.Windows, healthy.Specification, EncoderScratchSetup.Capture(320, 200, 0), healthy.ScratchLocator),
            };
            foreach (EncodeJob job in refused)
            {
                IEncodeSession session;
                Assert.Equal(EncodeStatus.Failed, _setup.Encoder.Begin(job, EncoderScratchSetup.Cut(Generous), CancellationToken.None, out session).Status);
                Assert.Null(session);
            }
            Assert.Empty(_setup.Evidence.Requests());
            Assert.False(File.Exists(healthy.ScratchLocator));
            Assert.False(File.Exists(Path.Combine(_setup.Root, "outside.mp4")));
            Assert.Equal(EncodeStatus.Finalized, _setup.EncodeWhole(healthy).Status);
        }

        [Fact]
        public void EncodeFor_DefinitiveInputFaults_FailTheSession_StorageUnavailable_OnlyStopsTheSlice()
        {
            EvidenceReference good = _setup.Image("good", 320, 200, Color.White);
            byte[] notJpeg = System.Text.Encoding.ASCII.GetBytes("this is not a jpeg at all");
            _setup.Evidence.Store("text", notJpeg);
            byte[] huge = { 0xFF, 0xD8, 0xFF, 0xC0, 0x00, 0x11, 0x08, 0x23, 0x28, 0x23, 0x28, 0x03, 1, 0x22, 0, 2, 0x11, 1, 3, 0x11, 1, 0xFF, 0xD9 };
            _setup.Evidence.Store("huge", huge);
            var cases = new[]
            {
                Tuple.Create("retired", Fault(good, "retired", new PayloadAnswer(PayloadStatus.Retired, default(ImmutableArray<byte>), 0, null, RetainedDataUnavailableReason.None)), "Retired"),
                Tuple.Create("missing", Fault(good, "missing", new PayloadAnswer(PayloadStatus.Missing, default(ImmutableArray<byte>), 0, null, RetainedDataUnavailableReason.None)), "Missing"),
                Tuple.Create("expected", Fault(good, "expected", new PayloadAnswer(PayloadStatus.Unavailable, default(ImmutableArray<byte>), 0, null, RetainedDataUnavailableReason.ExpectedDataMissing)), "ExpectedDataMissing"),
                Tuple.Create("mismatch", Fault(good, "mismatch", new PayloadAnswer(PayloadStatus.Unavailable, default(ImmutableArray<byte>), 0, null, RetainedDataUnavailableReason.DigestMismatch)), "DigestMismatch"),
                Tuple.Create("digest", new EvidenceReference(EncoderScratchSetup.Execution, "good", 1, "g1", good.Length, new string('0', 64)), "digest"),
                Tuple.Create("length", new EvidenceReference(EncoderScratchSetup.Execution, "good", 1, "g1", good.Length + 1, good.Sha256), "length"),
                Tuple.Create("text", EncoderScratchSetup.Reference("text", notJpeg), "not a JPEG"),
                Tuple.Create("huge", EncoderScratchSetup.Reference("huge", huge), "dimensions"),
            };
            foreach (Tuple<string, EvidenceReference, string> fault in cases)
            {
                EncodeJob job = _setup.Job("fault-" + fault.Item1, EncoderScratchSetup.Window("w", 0, 5000000, EncoderScratchSetup.Frame(fault.Item2, 0, false)));
                IEncodeSession session;
                Assert.Equal(EncodeStatus.Started, _setup.Encoder.Begin(job, EncoderScratchSetup.Cut(Generous), CancellationToken.None, out session).Status);
                EncodeSlice slice = session.EncodeFor(TimeSpan.FromSeconds(5), EncoderScratchSetup.Cut(Generous), CancellationToken.None);
                Assert.True(slice.Status == EncodeStatus.Failed, fault.Item1 + " answered " + slice.Status);
                Assert.Equal(0, slice.FramesWritten);
                EncodeOutcome ended = session.Finalize(EncoderScratchSetup.Cut(Generous), CancellationToken.None);
                Assert.Equal(EncodeStatus.Failed, ended.Status);
                Assert.Contains(fault.Item3, ended.Failure);
                Assert.True(ended.Failure.Length <= 256);
            }

            _setup.Evidence.Fault("good", new PayloadAnswer(PayloadStatus.Unavailable, default(ImmutableArray<byte>), 0, null, RetainedDataUnavailableReason.Storage));
            EncodeJob transient = _setup.Job("transient", EncoderScratchSetup.Window("w", 0, 5000000, EncoderScratchSetup.Frame(good, 0, false)));
            IEncodeSession open;
            Assert.Equal(EncodeStatus.Started, _setup.Encoder.Begin(transient, EncoderScratchSetup.Cut(Generous), CancellationToken.None, out open).Status);
            EncodeSlice stalled = open.EncodeFor(TimeSpan.FromSeconds(5), EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.Equal(EncodeStatus.Started, stalled.Status);
            Assert.Equal(0, stalled.FramesWritten);
            Assert.False(stalled.AllFramesWritten);
            _setup.Evidence.Clear("good");
            EncodeSlice healthy = open.EncodeFor(TimeSpan.FromSeconds(5), EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.Equal(EncodeStatus.Started, healthy.Status);
            Assert.True(healthy.AllFramesWritten);
            Assert.Equal(EncodeStatus.Finalized, open.Finalize(EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
        }

        [Fact]
        public void EncodeFor_ReaderCapacity_StopsOnlyTheSlice_ThenTheSameSessionEncodesTheRetainedFrame()
        {
            EvidenceReference frame = _setup.Image("capacity", 320, 200, Color.Orange);
            _setup.Evidence.Fault("capacity", new PayloadAnswer(PayloadStatus.Unavailable,
                default(ImmutableArray<byte>), 0, null, RetainedDataUnavailableReason.ReaderCapacity));
            EncodeJob job = _setup.Job("reader-capacity", EncoderScratchSetup.Window("w", 0, 5000000,
                EncoderScratchSetup.Frame(frame, 0, false)));
            IEncodeSession session;
            Assert.Equal(EncodeStatus.Started, _setup.Encoder.Begin(job, EncoderScratchSetup.Cut(Generous),
                CancellationToken.None, out session).Status);

            EncodeSlice pressure = session.EncodeFor(TimeSpan.FromSeconds(5), EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.Single(_setup.Evidence.Requests(), request => request.Item.ItemId == frame.ItemId);
            Assert.Equal(EncodeStatus.Started, pressure.Status);
            Assert.Equal(0, pressure.FramesWritten);
            Assert.False(pressure.AllFramesWritten);

            _setup.Evidence.Clear("capacity");
            IEncodeSession resumed;
            Assert.Equal(EncodeStatus.Started, _setup.Encoder.Begin(job, EncoderScratchSetup.Cut(Generous),
                CancellationToken.None, out resumed).Status);
            Assert.Same(session, resumed);
            EncodeSlice healthy = resumed.EncodeFor(TimeSpan.FromSeconds(5), EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.Equal(EncodeStatus.Started, healthy.Status);
            Assert.Equal(1, healthy.FramesWritten);
            Assert.True(healthy.AllFramesWritten);
            Assert.Equal(EncodeStatus.Finalized, resumed.Finalize(EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
            DecodeBackOutcome decoded = _setup.Encoder.DecodeBack(job.ScratchLocator, 1,
                EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.Equal(DecodeBackStatus.Decoded, decoded.Status);
            Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(EncodeTimeline.Represented(job.Windows), decoded));
            AssertBinding(job.ScratchLocator, decoded.Binding);
        }

        // [Constraint] The SOF header and reference are known; the opaque GDI decode failure does not establish an
        //   immutable input contradiction. This actual malformed-entropy challenge is not a memory-exhaustion proof.
        [Fact]
        public void OpaqueImageDecodeFailure_IsUnavailable_ThenCleanAbandonAllowsHealthyDifferentJob()
        {
            byte[] bytes = { 0xFF, 0xD8, 0xFF, 0xC0, 0x00, 0x11, 0x08, 0x00, 0xC8, 0x01, 0x40,
                0x03, 1, 0x22, 0, 2, 0x11, 1, 3, 0x11, 1, 0xFF, 0xD9 };
            _setup.Evidence.Store("opaque", bytes);
            EvidenceReference item = EncoderScratchSetup.Reference("opaque", bytes);
            EncodeJob job = _setup.Job("opaque", EncoderScratchSetup.Window("w", 0, 5000000,
                EncoderScratchSetup.Frame(item, 0, false)));
            IEncodeSession session;
            Assert.Equal(EncodeStatus.Started, _setup.Encoder.Begin(job, EncoderScratchSetup.Cut(Generous), CancellationToken.None, out session).Status);
            Assert.Equal(EncodeStatus.Unavailable, session.EncodeFor(TimeSpan.FromSeconds(5), EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
            Assert.Equal(EncodeStatus.Unavailable, session.Finalize(EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
            EncodeOutcome joined = session.Abandon(EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.Equal(EncodeStatus.Abandoned, joined.Status);
            Assert.NotNull(joined.Failure);
            Assert.Null(joined.NativeCall);
            Assert.Null(joined.NativeHResult);
            Assert.True(File.Exists(job.ScratchLocator));
            EncodeJob healthy = _setup.Job("after-opaque", EncoderScratchSetup.Window("gap", 0, 5000000));
            Assert.Equal(EncodeStatus.Finalized, _setup.EncodeWhole(healthy).Status);
            DecodeBackOutcome decoded = _setup.Encoder.DecodeBack(healthy.ScratchLocator, 1, EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.Equal(DecodeBackStatus.Decoded, decoded.Status);
            Assert.Equal(1, decoded.DecodedFrames);
            Assert.NotNull(decoded.Binding);
        }

        // [Constraint] The physically present top-level box exceeds only the existing materialization budget; its
        //   interior is not claimed verified. The other file positively contradicts its declared box length.
        [Fact]
        public void Decode_MetadataMaterializationLimit_IsUnavailableWithBinding_WhileTruncatedBoxIsUndecodable()
        {
            string limited = _setup.Locator("metadata-limit");
            Directory.CreateDirectory(Path.GetDirectoryName(limited));
            int length = (1 << 20) + 73;
            using (var stream = new FileStream(limited, FileMode.CreateNew, FileAccess.Write))
            {
                byte[] header = { (byte)(length >> 24), (byte)(length >> 16), (byte)(length >> 8), (byte)length,
                    (byte)'m', (byte)'o', (byte)'o', (byte)'v' };
                stream.Write(header, 0, header.Length);
                stream.SetLength(length);
            }
            DecodeBackOutcome unavailable = _setup.Encoder.DecodeBack(limited, 0, EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.Equal(DecodeBackStatus.Unavailable, unavailable.Status);
            Assert.Equal(length, unavailable.Binding.Length);
            using (var stream = File.OpenRead(limited))
            using (var sha = SHA256.Create())
                Assert.Equal(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant(), unavailable.Binding.Sha256);
            Assert.Null(unavailable.NativeCall);
            Assert.Null(unavailable.NativeHResult);
            string truncated = _setup.Locator("metadata-truncated");
            File.WriteAllBytes(truncated, new byte[] { 0, 0, 0, 64, (byte)'m', (byte)'o', (byte)'o', (byte)'v' });
            DecodeBackOutcome contradiction = _setup.Encoder.DecodeBack(truncated, 0, EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.Equal(DecodeBackStatus.Undecodable, contradiction.Status);
            Assert.Equal(8, contradiction.Binding.Length);
            EncodeJob healthy = _setup.Job("after-metadata-limit", EncoderScratchSetup.Window("gap", 0, 5000000));
            Assert.Equal(EncodeStatus.Finalized, _setup.EncodeWhole(healthy).Status);
            Assert.Equal(DecodeBackStatus.Decoded, _setup.Encoder.DecodeBack(healthy.ScratchLocator, 1,
                EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
        }

        [Fact]
        public void HeldNativeCall_CallerCutLapses_IsUnfinished_OthersAreBusy_ThenTheSameJobResumesTheSession()
        {
            EvidenceReference held = _setup.Image("held", 320, 200, Color.Orange);
            EvidenceReference other = _setup.Image("other", 320, 200, Color.Purple);
            EncodeJob job = _setup.Job("acting", EncoderScratchSetup.Window("w", 0, 5000000, EncoderScratchSetup.Frame(held, 0, false), EncoderScratchSetup.Frame(other, 2500000, false)));
            IEncodeSession session;
            Assert.Equal(EncodeStatus.Started, _setup.Encoder.Begin(job, EncoderScratchSetup.Cut(Generous), CancellationToken.None, out session).Status);
            _setup.Evidence.Hold("held");
            var originalCut = EncoderScratchSetup.Cut(Short);
            EncodeSlice unfinished = session.EncodeFor(TimeSpan.FromSeconds(5), originalCut, CancellationToken.None);
            Assert.Equal(EncodeStatus.Unfinished, unfinished.Status);
            Assert.Equal(0, unfinished.FramesWritten);
            bool holding = _setup.Evidence.WaitHolding(TimeSpan.FromSeconds(10));
            _output.WriteLine("held-call stage=payload-witness holding=" + holding + " first=" + unfinished.Status +
                " frames=" + unfinished.FramesWritten + " reads=" + _setup.Evidence.Requests().Length +
                " charged=" + _setup.Memory.ChargedBytes + " nativeHeld=" + _setup.Memory.NativeMemoryHeld);
            Assert.True(holding, "stage=payload-witness: the held item read must actually start before testing late completion");
            Assert.Equal(TimeSpan.Zero, originalCut.Remaining(TimeProvider.System.GetElapsedTime(originalCut.EntryTimestamp)));

            IEncodeSession none;
            EncodeJob otherJob = _setup.Job("waiting", EncoderScratchSetup.Window("w", 0, 5000000));
            Assert.Equal(EncodeStatus.Busy, _setup.Encoder.Begin(otherJob, EncoderScratchSetup.Cut(Short), CancellationToken.None, out none).Status);
            var otherAttempt = new ExecutionBinding(_setup.Binding.Root, _setup.Binding.ExecutionId, "activation-2");
            Assert.Equal(EncodeStatus.Busy, _setup.Encoder.Begin(new EncodeJob(otherAttempt, job.Job, job.Windows, job.Specification, job.Capture, job.ScratchLocator), EncoderScratchSetup.Cut(Short), CancellationToken.None, out none).Status);
            Assert.Null(none);
            Assert.Equal(DecodeBackStatus.Busy, _setup.Encoder.DecodeBack(_setup.Locator("waiting"), 1, EncoderScratchSetup.Cut(Short), CancellationToken.None).Status);
            Assert.Equal(CleanupOutcome.Remaining, _setup.Encoder.RemoveScratch(job.ScratchLocator, EncoderScratchSetup.Cut(Short), CancellationToken.None));
            Assert.Equal(EncodeStatus.Unfinished, session.EncodeFor(TimeSpan.FromSeconds(5), EncoderScratchSetup.Cut(Short), CancellationToken.None).Status);

            PayloadRequest heldRead = Assert.Single(_setup.Evidence.Requests());
            Assert.Equal(originalCut, heldRead.Cut);
            _setup.Evidence.Release();
            var deliveryCut = EncoderScratchSetup.Cut(Generous);
            EncodeSlice delivered = session.EncodeFor(TimeSpan.FromSeconds(5), deliveryCut, CancellationToken.None);
            string deliveryStage = "stage=late-slice-receipt status=" + delivered.Status +
                " frames=" + delivered.FramesWritten + " all=" + delivered.AllFramesWritten +
                " reads=" + _setup.Evidence.Requests().Length + " originalReadCut=" + heldRead.Cut.EntryTimestamp +
                " deliveryCut=" + deliveryCut.EntryTimestamp;
            _output.WriteLine(deliveryStage);
            Assert.Equal(EncodeStatus.Started, delivered.Status);
            Assert.Equal(0, delivered.FramesWritten);
            Assert.False(delivered.AllFramesWritten);
            int deliveredReads = _setup.Evidence.Requests().Length;
            Assert.Equal(1, deliveredReads); // This return delivers the old body; it submits no fresh frame read.

            var completionCut = EncoderScratchSetup.Cut(Generous);
            EncodeSlice resumed = session.EncodeFor(TimeSpan.FromSeconds(5), completionCut, CancellationToken.None);
            string resumeStage = "stage=fresh-slice-after-late-receipt status=" + resumed.Status +
                " frames=" + resumed.FramesWritten + " all=" + resumed.AllFramesWritten +
                " reads=" + _setup.Evidence.Requests().Length + " originalCutRemaining=" +
                originalCut.Remaining(TimeProvider.System.GetElapsedTime(originalCut.EntryTimestamp)) +
                " charged=" + _setup.Memory.ChargedBytes + " sessionHeld=" + _setup.Memory.SessionMemoryHeld +
                " nativeHeld=" + _setup.Memory.NativeMemoryHeld;
            _output.WriteLine(resumeStage);
            Assert.Equal(EncodeStatus.Started, resumed.Status);
            Assert.True(resumed.FramesWritten >= 1, resumeStage + "; a genuinely fresh slice must report at least one cumulative frame");
            PayloadRequest[] freshReads = _setup.Evidence.Requests().Skip(deliveredReads).ToArray();
            Assert.NotEmpty(freshReads);
            Assert.All(freshReads, read => Assert.Equal(completionCut, read.Cut));
            IEncodeSession again;
            Assert.Equal(EncodeStatus.Started, _setup.Encoder.Begin(job, EncoderScratchSetup.Cut(Generous), CancellationToken.None, out again).Status);
            Assert.Same(session, again);
            while (!resumed.AllFramesWritten)
            {
                Assert.True(completionCut.Remaining(TimeProvider.System.GetElapsedTime(completionCut.EntryTimestamp)) > TimeSpan.Zero,
                    "stage=completion: the original finite test-phase cut ended without complete progress");
                int previous = resumed.FramesWritten;
                resumed = session.EncodeFor(TimeSpan.FromSeconds(5), completionCut, CancellationToken.None);
                Assert.Equal(EncodeStatus.Started, resumed.Status);
                Assert.True(resumed.FramesWritten >= previous, "stage=completion: cumulative frames moved backwards");
            }
            Assert.Equal(2, resumed.FramesWritten);
            Assert.Equal(EncodeStatus.Finalized, session.Finalize(EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
            Assert.Equal(EncodeStatus.Finalized, session.Finalize(EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
            DecodeBackOutcome decoded = _setup.Encoder.DecodeBack(job.ScratchLocator, 2, EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.Equal(2, decoded.DecodedFrames);
            Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(EncodeTimeline.Represented(job.Windows), decoded));
            Assert.Equal(EncodeStatus.Finalized, _setup.EncodeWhole(otherJob).Status);
        }

        [Fact]
        public void Retire_WhileACallActs_IsOwedWithTheActingJob_RetiredOnlyAfterItReturned_ThenRefusesWork()
        {
            EvidenceReference held = _setup.Image("held", 320, 200, Color.Orange);
            EncodeJob job = _setup.Job("retiring", EncoderScratchSetup.Window("w", 0, 5000000, EncoderScratchSetup.Frame(held, 0, false)));
            IEncodeSession session;
            Assert.Equal(EncodeStatus.Started, _setup.Encoder.Begin(job, EncoderScratchSetup.Cut(Generous), CancellationToken.None, out session).Status);
            _setup.Evidence.Hold("held");
            Assert.Equal(EncodeStatus.Unfinished, session.EncodeFor(TimeSpan.FromSeconds(5), EncoderScratchSetup.Cut(Short), CancellationToken.None).Status);
            Assert.True(_setup.Evidence.WaitHolding(TimeSpan.FromSeconds(10)));
            EncoderRetirement owed = _setup.Encoder.Retire(EncoderScratchSetup.Cut(Short), CancellationToken.None);
            Assert.Equal(EncoderRetirementStatus.Owed, owed.Status);
            Assert.Same(job.Job, owed.Acting);
            IEncodeSession none;
            Assert.Equal(EncodeStatus.Busy, _setup.Encoder.Begin(_setup.Job("late", EncoderScratchSetup.Window("w", 0, 5000000)), EncoderScratchSetup.Cut(Short), CancellationToken.None, out none).Status);

            _setup.Evidence.Release();
            Assert.Equal(EncoderRetirementStatus.Retired, _setup.Encoder.Retire(EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
            Assert.Equal(EncodeStatus.Busy, session.EncodeFor(TimeSpan.FromSeconds(5), EncoderScratchSetup.Cut(Short), CancellationToken.None).Status);
            Assert.Equal(EncoderRetirementStatus.Retired, _setup.Encoder.Retire(EncoderScratchSetup.Cut(Short), CancellationToken.None).Status);
        }

        [Fact]
        public void Retire_Unused_RetiresAtOnce_WithoutANativeContext_AndRefusesLaterWork()
        {
            var unused = EncoderMemorySetup.Encoder(Path.Combine(_setup.Root, "scratch"), _setup.Evidence, TimeProvider.System);
            Assert.Equal(EncoderRetirementStatus.Retired, unused.Retire(EncoderScratchSetup.Cut(Short), CancellationToken.None).Status);
            IEncodeSession none;
            Assert.Equal(EncodeStatus.Busy, unused.Begin(_setup.Job("after", EncoderScratchSetup.Window("w", 0, 5000000)), EncoderScratchSetup.Cut(Short), CancellationToken.None, out none).Status);
            Assert.False(File.Exists(_setup.Locator("after")));
        }

        [Fact]
        public void Abandon_LeavesItsPartialScratch_RemoveScratchRemovesOnlyThatLocator()
        {
            EncodeJob job = _setup.Job("abandoned", EncoderScratchSetup.Window("a", 0, 5000000), EncoderScratchSetup.Window("b", 0, 5000000));
            IEncodeSession session;
            Assert.Equal(EncodeStatus.Started, _setup.Encoder.Begin(job, EncoderScratchSetup.Cut(Generous), CancellationToken.None, out session).Status);
            Assert.Equal(CleanupOutcome.Remaining, _setup.Encoder.RemoveScratch(job.ScratchLocator, EncoderScratchSetup.Cut(Generous), CancellationToken.None));
            Assert.Equal(EncodeStatus.Failed, session.Finalize(EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
            Assert.Equal(EncodeStatus.Failed, session.Abandon(EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);

            EncodeJob second = _setup.Job("abandoned-2", EncoderScratchSetup.Window("a", 0, 5000000), EncoderScratchSetup.Window("b", 0, 5000000));
            Assert.Equal(EncodeStatus.Started, _setup.Encoder.Begin(second, EncoderScratchSetup.Cut(Generous), CancellationToken.None, out session).Status);
            Assert.Equal(EncodeStatus.Abandoned, session.Abandon(EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
            Assert.True(File.Exists(second.ScratchLocator));
            string sibling = _setup.Locator("sibling");
            File.WriteAllText(sibling, "another job's scratch");
            string outside = Path.Combine(_setup.Root, "outside.mp4");
            File.WriteAllText(outside, "not scratch");

            Assert.Equal(CleanupOutcome.Removed, _setup.Encoder.RemoveScratch(second.ScratchLocator, EncoderScratchSetup.Cut(Generous), CancellationToken.None));
            Assert.False(File.Exists(second.ScratchLocator));
            Assert.Equal(CleanupOutcome.AlreadyAbsent, _setup.Encoder.RemoveScratch(second.ScratchLocator, EncoderScratchSetup.Cut(Generous), CancellationToken.None));
            Assert.Equal(CleanupOutcome.Remaining, _setup.Encoder.RemoveScratch(outside, EncoderScratchSetup.Cut(Generous), CancellationToken.None));
            Assert.True(File.Exists(sibling));
            Assert.True(File.Exists(outside));
        }

        // [Constraint] Real files, no Media Foundation call. The setup's scratch root (root\scratch) is absent until
        //   a session creates it; PrepareScratchRoot creates it, empty, and a second call keeps it. Under a missing
        //   parent nothing is created, neither the root nor the parent. After the caller's cut ended nothing is
        //   created. Neither of the two extra encoders started a native context, so each retires at once.
        [Fact]
        public void PrepareScratchRoot_CreatesOnlyTheRootItself_WhenItsParentExists_NeverAMissingAncestor_NothingAfterTheCut()
        {
            _output.WriteLine("retained leaf evidence: " + _setup.Root);
            string root = Path.Combine(_setup.Root, "scratch");
            Assert.False(Directory.Exists(root));
            _setup.Encoder.PrepareScratchRoot(EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.True(Directory.Exists(root));
            Assert.Empty(Directory.EnumerateFileSystemEntries(root));
            _setup.Encoder.PrepareScratchRoot(EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.True(Directory.Exists(root));

            string parent = Path.Combine(_setup.Root, "missing-data-root");
            var orphan = EncoderMemorySetup.Encoder(Path.Combine(parent, ".video-scratch"), _setup.Evidence, TimeProvider.System);
            orphan.PrepareScratchRoot(EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.False(Directory.Exists(parent));

            string lateRoot = Path.Combine(_setup.Root, "late");
            var late = EncoderMemorySetup.Encoder(lateRoot, _setup.Evidence, TimeProvider.System);
            late.PrepareScratchRoot(EncoderScratchSetup.Cut(TimeSpan.Zero), CancellationToken.None);
            Assert.False(Directory.Exists(lateRoot));

            Assert.Equal(EncoderRetirementStatus.Retired, orphan.Retire(EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
            Assert.Equal(EncoderRetirementStatus.Retired, late.Retire(EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
        }

        // [Constraint] Real files only. A file at the configured path is never replaced. A missing parent keeps the
        //   first provision unfulfilled; once its deployment owner supplies the parent, the same encoder provides
        //   the leaf on retry, including after native retirement. The operation promises no storage-health finding.
        [Fact]
        public void PrepareScratchRoot_KeepsAnExistingFile_AndProvidesTheLeafWhenItsParentLaterAppears_EvenAfterRetire()
        {
            _output.WriteLine("retained retry evidence: " + _setup.Root);
            string file = Path.Combine(_setup.Root, "not-a-directory");
            File.WriteAllText(file, "kept");
            var blocked = EncoderMemorySetup.Encoder(file, _setup.Evidence, TimeProvider.System);
            blocked.PrepareScratchRoot(EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.Equal("kept", File.ReadAllText(file));
            Assert.False(Directory.Exists(file));

            string parent = Path.Combine(_setup.Root, "later-parent");
            string leaf = Path.Combine(parent, "scratch");
            var retry = EncoderMemorySetup.Encoder(leaf, _setup.Evidence, TimeProvider.System);
            retry.PrepareScratchRoot(EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.False(Directory.Exists(parent));
            Assert.Equal(EncoderRetirementStatus.Retired, retry.Retire(EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
            Directory.CreateDirectory(parent);
            retry.PrepareScratchRoot(EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.True(Directory.Exists(leaf));
            Assert.Empty(Directory.EnumerateFileSystemEntries(leaf));
            Assert.Equal(EncoderRetirementStatus.Retired, blocked.Retire(EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
        }

        // [Constraint] Both rooted-relative forms would resolve inside the owned setup root, so the old guard can be
        //   challenged without creating a foreign directory. The declared full-path precondition rejects both forms.
        [Fact]
        public void PrepareScratchRoot_RejectsRootRelativeAndDriveRelativeNames_WithoutResolvingAmbientPaths()
        {
            string driveRelative = _setup.DriveRelativeLeaf("drive-relative");
            string rootRelative = Path.Combine(_setup.Root, "root-relative").Substring(2);
            foreach (string path in new[] { driveRelative, rootRelative })
            {
                string full = Path.GetFullPath(path);
                Assert.True(full.StartsWith(_setup.Root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
                var encoder = EncoderMemorySetup.Encoder(path, _setup.Evidence, TimeProvider.System);
                encoder.PrepareScratchRoot(EncoderScratchSetup.Cut(Generous), CancellationToken.None);
                Assert.False(Directory.Exists(full));
                Assert.Equal(EncoderRetirementStatus.Retired, encoder.Retire(EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
            }
        }

        // [Constraint] Held-out timing profiles on this host: the deployed default4, grammar lower bound1, and
        //   non-divisor7/held-out29fps, using fresh product-shaped jitter not a saved sink row. Exact decoded timings
        //   are printed for independent inspection; no arbitrary tolerance or support restriction is introduced.
        [Fact]
        public void Sink_AtDefaultLowerBoundNonDivisorAndHeldOutRates_RechecksExactTiming_WithoutChangingTheProfile()
        {
            _output.WriteLine("retained profile evidence: " + _setup.Root);
            long[] durations = new long[48];
            for (int i = 0; i < durations.Length; i++) durations[i] = 2500000 + ((i * 104729L + 20261027) % 330001);
            foreach (int fps in new[] { 1, 4, 7, 29 })
            {
                VideoSpecification video = EncoderScratchSetup.ProductVideo(fps);
                EncodeJob job = _setup.Job("profile-" + fps, video, EncoderScratchSetup.Durations(durations));
                Assert.Equal(EncodeStatus.Finalized, _setup.EncodeWhole(job).Status);
                DecodeBackOutcome decoded = _setup.Encoder.DecodeBack(job.ScratchLocator, durations.Length, EncoderScratchSetup.Cut(Generous), CancellationToken.None);
                _output.WriteLine("fps=" + fps + " status=" + decoded.Status + " timescale=" + decoded.TimescaleHz + " frames=" + decoded.DecodedFrames);
                _output.WriteLine("input100ns=" + string.Join(",", durations));
                Assert.Equal(DecodeBackStatus.Decoded, decoded.Status);
                _output.WriteLine("presentations=" + string.Join(",", decoded.Samples.Select(s => s.Presentation)));
                _output.WriteLine("durations=" + string.Join(",", decoded.Samples.Select(s => s.Duration)));
                Assert.Equal(durations.Length, decoded.DecodedFrames);
                Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(EncodeTimeline.Represented(job.Windows), decoded));
                AssertBinding(job.ScratchLocator, decoded.Binding);
            }
        }

        private EvidenceReference Fault(EvidenceReference like, string itemId, PayloadAnswer answer)
        {
            _setup.Evidence.Fault(itemId, answer);
            return new EvidenceReference(like.ExecutionId, itemId, like.InventoryRevision, like.Generation, like.Length, like.Sha256);
        }

        private static void AssertBinding(string locator, ContentBinding binding)
        {
            byte[] file = File.ReadAllBytes(locator);
            Assert.NotNull(binding);
            Assert.Equal(file.LongLength, binding.Length);
            using (var sha = new SHA256Managed())
                Assert.Equal(EncoderScratchSetup.Hex(sha.ComputeHash(file)), binding.Sha256);
        }
    }
}
