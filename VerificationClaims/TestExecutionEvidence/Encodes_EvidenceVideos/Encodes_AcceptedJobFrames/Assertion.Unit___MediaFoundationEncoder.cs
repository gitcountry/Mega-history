//◆ Scope: Check real encoding, file authority, timing, disclosure and physical retirement.
using System;
using System.Collections.Immutable;
using System.Drawing;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.Tests.TestFacilities.Controls_FileOplocks;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    public sealed class MediaFoundationEncoderUnitTest
    {
        [Fact]
        public void LongFinalHold_LeavesOneClosingSampleWithoutChangingTheOpeningGapOrDuration()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    ReaskingEncoder encoder = roots.OwnedEncoder(time, new FramingRulesSubstitute());
                    const string FrameName = "frames/frame-000000000001.jpg";
                    byte[] jpeg = roots.WriteOwnedJpeg(roots.InExecution("exec-a", FrameName), 64, 48,
                        Color.Blue, Color.Red);
                    long second = TimeSpan.TicksPerSecond;
                    WindowFact window = EncodeJobsTestData.Window("w1", "exec-a", 0L, 66 * second,
                        EncodeJobsTestData.Frame(6 * second, FrameName, jpeg.Length, OwnedEncoderRootsSetup.Digest(jpeg)));
                    string scratch = roots.ScratchLocator("attempt-1.mp4");
                    Produced(encoder, time, EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1",
                        "attempt-1", scratch, EncodeJobsTestData.ProductVideo(), EncodeJobsTestData.ProductCapture(),
                        window));
                    DecodeBackOutcome movie = encoder.DecodeBack(ScratchTarget(roots, "exec-a", scratch),
                        3, Cut(time, 120), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Decoded, movie.Status);
                    Assert.Equal(3, movie.DecodedFrames);
                    Assert.Equal(4000, movie.TimescaleHz);
                    Assert.Collection(movie.Samples,
                        opening => { Assert.Equal(0, opening.Presentation); Assert.Equal(24000, opening.Duration); },
                        hold => { Assert.Equal(24000, hold.Presentation); Assert.Equal(239000, hold.Duration); },
                        closing => { Assert.Equal(263000, closing.Presentation); Assert.Equal(1000, closing.Duration); });
                    Assert.Equal(EncoderRetirementStatus.Retired,
                        encoder.Retire(Cut(time, 120), CancellationToken.None).Status);
                }
                catch (Exception failure) { primary = failure; }
                roots.Settle(primary);
            }
        }

        [Fact]
        public void DecodeBack_RefusesAdditionalTrackAndWrongProfile_WhileKeepingValidOutput()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    ReaskingEncoder encoder = roots.OwnedEncoder(time, new FramingRulesSubstitute());
                    const string FrameName = "frames/frame-000000000001.jpg";
                    byte[] jpeg = roots.WriteOwnedJpeg(roots.InExecution("exec-a", FrameName), 64, 48,
                        Color.Blue, Color.Red);
                    WindowFact window = EncodeJobsTestData.Window("w1", "exec-a", 0L, 2500000L,
                        EncodeJobsTestData.Frame(0L, FrameName, jpeg.Length, OwnedEncoderRootsSetup.Digest(jpeg)));
                    string scratch = roots.ScratchLocator("attempt-1.mp4");
                    byte[] original = Produced(encoder, time, EncodeJobsTestData.Job(roots.SourceRoot, "exec-a",
                        "act-1", "job-1", "attempt-1", scratch, EncodeJobsTestData.ProductVideo(),
                        EncodeJobsTestData.ProductCapture(), window));
                    Assert.Equal("moov", FinalTopLevelBoxType(original));

                    int moov = SpecimenBox(original, 0, original.Length, "moov");
                    int track = SpecimenBox(original, moov + 8, original.Length, "trak");
                    int trackEnd = track + SpecimenU32(original, track);
                    int tkhd = SpecimenBox(original, track + 8, trackEnd, "tkhd");
                    int mvhd = SpecimenBox(original, moov + 8, original.Length, "mvhd");
                    int trackId = tkhd + 8 + (original[tkhd + 8] == 1 ? 20 : 12);
                    Assert.Equal(1, SpecimenU32(original, trackId));
                    byte[] twoTracks = new byte[original.Length + trackEnd - track];
                    Array.Copy(original, twoTracks, original.Length);
                    Array.Copy(original, track, twoTracks, original.Length, trackEnd - track);
                    SetSpecimenU32(twoTracks, moov, twoTracks.Length - moov);
                    SetSpecimenU32(twoTracks, mvhd + SpecimenU32(original, mvhd) - 4, 3);
                    SetSpecimenU32(twoTracks, original.Length + trackId - track, 2);

                    int mdia = SpecimenBox(original, track + 8, trackEnd, "mdia");
                    int minf = SpecimenChild(original, mdia, "minf");
                    int stbl = SpecimenChild(original, minf, "stbl");
                    int stsd = SpecimenChild(original, stbl, "stsd");
                    int avc1 = SpecimenBox(original, stsd + 16, stsd + SpecimenU32(original, stsd), "avc1");
                    int avcC = SpecimenBox(original, avc1 + 8 + 78, avc1 + SpecimenU32(original, avc1), "avcC");
                    Assert.Equal(66, original[avcC + 9]);
                    byte[] wrongProfile = (byte[])original.Clone();
                    wrongProfile[avcC + 9] = 100;

                    string extraTrack = roots.WriteOwnedFile(roots.ScratchLocator("two-tracks.mp4"), twoTracks);
                    string changedProfile = roots.WriteOwnedFile(roots.ScratchLocator("wrong-profile.mp4"),
                        wrongProfile);
                    DecodeBackOutcome valid = encoder.DecodeBack(ScratchTarget(roots, "exec-a", scratch),
                        1, Cut(time, 120), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Decoded, valid.Status);
                    Assert.Equal(1, valid.DecodedFrames);
                    DecodeBackOutcome extra = encoder.DecodeBack(ScratchTarget(roots, "exec-a", extraTrack),
                        1, Cut(time, 120), CancellationToken.None);
                    DecodeBackOutcome wrong = encoder.DecodeBack(ScratchTarget(roots, "exec-a", changedProfile),
                        1, Cut(time, 120), CancellationToken.None);
                    Assert.Equal(new[] { DecodeBackStatus.Undecodable, DecodeBackStatus.Undecodable },
                        new[] { extra.Status, wrong.Status });
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(twoTracks), extra.Binding.Sha256);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(wrongProfile), wrong.Binding.Sha256);
                    Assert.Equal(EncoderRetirementStatus.Retired,
                        encoder.Retire(Cut(time, 120), CancellationToken.None).Status);
                }
                catch (Exception failure) { primary = failure; }
                roots.Settle(primary);
            }
        }

        //◆ Scope:        Mutate ordinary 32-bit boxes in this case's own small encoded file.
        private static int SpecimenChild(byte[] bytes, int parent, string kind)
        {
            return SpecimenBox(bytes, parent + 8, parent + SpecimenU32(bytes, parent), kind);
        }

        private static int SpecimenBox(byte[] bytes, int start, int end, string kind)
        {
            for (int at = start; at <= end - 8;)
            {
                int size = SpecimenU32(bytes, at);
                Assert.InRange(size, 8, end - at);
                if (System.Text.Encoding.ASCII.GetString(bytes, at + 4, 4) == kind) return at;
                at += size;
            }
            throw new InvalidOperationException("Produced specimen has no " + kind + " box");
        }

        private static int SpecimenU32(byte[] bytes, int at)
        {
            return (bytes[at] << 24) | (bytes[at + 1] << 16) | (bytes[at + 2] << 8) | bytes[at + 3];
        }

        private static void SetSpecimenU32(byte[] bytes, int at, int value)
        {
            for (int index = 3; index >= 0; index--)
            {
                bytes[at + index] = (byte)value;
                value >>= 8;
            }
        }


        //◆ Invariant:    Each operation stamps its cut on the provider the owner received. The case elapses the bound
        //◆               by advancing that clock.
        private static MonotonicCut Cut(TimeProvider time, double seconds = 5)
        {
            return new MonotonicCut(time.GetTimestamp(), TimeSpan.FromSeconds(seconds));
        }

        //◆ Scope:
        //◆   Covers:     Exercise real Media Foundation and observe its actual call and HRESULT.
        //◆   Excludes:   A universal frame-rate ceiling.
        [Fact]
        public void Begin_InitialConfiguredRepresentationRejected_PreservesActualCauseThenHealthyWorkProgresses()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    var jpeg = new FramingRulesSubstitute();
                    ReaskingEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();

                    const string FrameName = "frames/frame-000000000001.jpg";
                    byte[] frameBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", FrameName), 64, 48,
                        Color.FromArgb(0x18, 0x88, 0xC8), Color.FromArgb(0xC8, 0x38, 0x18));
                    WindowFact window = EncodeJobsTestData.Window("w1", "exec-a", 0L, 2500000L,
                        EncodeJobsTestData.Frame(0L, FrameName, frameBytes.Length,
                            OwnedEncoderRootsSetup.Digest(frameBytes)));
                    ImmutableArray<TimelineInterval> represented =
                        EncodeTimeline.Represented(ImmutableArray.Create(window));
                    Assert.Equal(1, represented.Length);

                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Change only FramesPerSecond from the product profile.
                    //◇   Because:    The native rejection can be attributed to that field.
                    var extreme = new VideoSpecification(960, 600, int.MaxValue, 700000, 100663296L);
                    string rejectedScratch = roots.ScratchLocator("attempt-rejected.mp4");
                    EncodeJob rejecting = EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1",
                        "attempt-1", rejectedScratch, extreme, capture, window);

                    IEncodeSession none;
                    EncodeOutcome refused = encoder.Begin(rejecting, Cut(time, 120), CancellationToken.None, out none);
                    Assert.True(refused.Status == EncodeStatus.Failed,
                        "expected Failed from the real initial SetInputMediaType rejection, observed "
                        + refused.Status + "; Failure=" + (refused.Failure ?? "(none)")
                        + "; NativeCall=" + (refused.NativeCall ?? "(none)"));
                    Assert.Null(none);
                    Assert.Equal("SetInputMediaType", refused.NativeCall);
                    Assert.True(refused.NativeHResult.HasValue, "the initial rejection carried no HResult");
                    Assert.Equal(unchecked((int)0xc00d36b4), refused.NativeHResult.Value);
                    Assert.Equal("the configured encoder rejected the job's frozen representation", refused.Failure);

                    Assert.Empty(jpeg.Calls());

                    //◆ BoundInference:
                    //◆   From:       Refused scratch is removed and the same owner admits a distinct job.
                    //◆   Warrants:   The scratch is removable and the slot reusable. The case still removes any
                    //◆               residue.
                    CleanupOutcome removal = encoder.RemoveScratch(rejectedScratch, Cut(time, 120), CancellationToken.None);
                    Assert.True(removal == CleanupOutcome.Removed || removal == CleanupOutcome.AlreadyAbsent,
                        "expected the rejected opening's own file to be removable, observed " + removal);
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(rejectedScratch));

                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Encode a different ordinary job on the same owner.
                    //◇   Because:    A successful independent decode establishes usable output after the rejected
                    //◇               opening freed native custody.
                    VideoSpecification product = EncodeJobsTestData.ProductVideo();
                    string scratch = roots.ScratchLocator("attempt-healthy.mp4");
                    EncodeJob healthy = EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-2",
                        "attempt-2", scratch, product, capture, window);
                    IEncodeSession session;
                    EncodeOutcome opened = encoder.Begin(healthy, Cut(time, 120), CancellationToken.None, out session);
                    Assert.Equal(EncodeStatus.Started, opened.Status);
                    Assert.NotNull(session);
                    EncodeSlice written = session.EncodeFor(TimeSpan.FromSeconds(90), Cut(time, 120),
                        CancellationToken.None);
                    Assert.Equal(EncodeStatus.Started, written.Status);
                    Assert.True(written.AllFramesWritten);
                    Assert.Equal(EncodeStatus.Finalized,
                        session.Finalize(Cut(time, 120), CancellationToken.None).Status);

                    FramingRulesSubstitute.Submitted[] submitted = jpeg.Calls();
                    Assert.Equal(1, submitted.Length);
                    Assert.Equal(frameBytes.Length, submitted[0].Length);
                    DecodedNv12 independent = roots.OwnedDecoder().Decode(scratch, represented.Length + 2);
                    Assert.Equal(represented.Length, independent.Frames.Count);

                    Assert.Equal(EncoderRetirementStatus.Retired,
                        encoder.Retire(Cut(time, 120), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Put a case-owned file at the required scratch directory and remove it before retry.
        //◇   Because:    This isolates a real managed directory failure from an inadmissible path or a spent owner.
        [Fact]
        public void Begin_ManagedDirectoryFailureHasNoInventedNativeFactThenHealthyWorkProgresses()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    var jpeg = new FramingRulesSubstitute();
                    ReaskingEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification video = EncodeJobsTestData.ProductVideo();
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();

                    const string FrameName = "frames/frame-000000000001.jpg";
                    byte[] frameBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", FrameName), 64, 48,
                        Color.FromArgb(0x18, 0x88, 0xC8), Color.FromArgb(0xC8, 0x38, 0x18));
                    WindowFact window = EncodeJobsTestData.Window("w1", "exec-a", 0L, 2500000L,
                        EncodeJobsTestData.Frame(0L, FrameName, frameBytes.Length,
                            OwnedEncoderRootsSetup.Digest(frameBytes)));
                    ImmutableArray<TimelineInterval> represented =
                        EncodeTimeline.Represented(ImmutableArray.Create(window));
                    Assert.Equal(1, represented.Length);

                    string leaf = roots.ScratchLocator("occupied-leaf");
                    var obstacle = new byte[] { 4, 5, 6, 7 };
                    roots.WriteOwnedFile(leaf, obstacle);
                    string scratch = Path.Combine(leaf, "attempt-1.mp4");
                    EncodeJob job = EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1",
                        "attempt-1", scratch, video, capture, window);

                    //◆ BoundInference:
                    //◆   From:       Refusal from the blocked managed directory creation.
                    //◆   Warrants:   Startup uncertainty with the managed cause and no Media Foundation call or
                    //◆               HRESULT.
                    IEncodeSession none;
                    EncodeOutcome refused = encoder.Begin(job, Cut(time, 120), CancellationToken.None, out none);
                    Assert.True(refused.Status == EncodeStatus.StartupFailed,
                        "expected StartupFailed from the occupied scratch leaf, observed " + refused.Status
                        + "; Failure=" + (refused.Failure ?? "(none)")
                        + "; NativeCall=" + (refused.NativeCall ?? "(none)"));
                    Assert.Null(none);
                    Assert.Equal(scratch, refused.ScratchLocator);
                    Assert.NotNull(refused.Failure);
                    Assert.Null(refused.NativeCall);
                    Assert.False(refused.NativeHResult.HasValue);

                    Assert.True(OwnedEncoderRootsSetup.FilePresent(leaf));
                    Assert.False(OwnedEncoderRootsSetup.DirectoryPresent(leaf));
                    Assert.Equal(obstacle, File.ReadAllBytes(leaf));
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(scratch));
                    Assert.Empty(jpeg.Calls());

                    File.Delete(leaf);
                    IEncodeSession session;
                    EncodeOutcome opened = encoder.Begin(job, Cut(time, 120), CancellationToken.None, out session);
                    Assert.Equal(EncodeStatus.Started, opened.Status);
                    Assert.NotNull(session);
                    EncodeSlice written = session.EncodeFor(TimeSpan.FromSeconds(90), Cut(time, 120),
                        CancellationToken.None);
                    Assert.Equal(EncodeStatus.Started, written.Status);
                    Assert.True(written.AllFramesWritten);
                    Assert.Equal(EncodeStatus.Finalized,
                        session.Finalize(Cut(time, 120), CancellationToken.None).Status);
                    Assert.True(OwnedEncoderRootsSetup.DirectoryPresent(leaf));

                    FramingRulesSubstitute.Submitted[] submitted = jpeg.Calls();
                    Assert.Equal(1, submitted.Length);
                    Assert.Equal(frameBytes.Length, submitted[0].Length);
                    DecodedNv12 independent = roots.OwnedDecoder().Decode(scratch, represented.Length + 2);
                    Assert.Equal(represented.Length, independent.Frames.Count);

                    Assert.Equal(EncoderRetirementStatus.Retired,
                        encoder.Retire(Cut(time, 120), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use literal SinkObservations rows and compare every observed sample.
        //◇   Because:    Exchanging two interior durations preserves total time and fails the element-wise oracle.
        [Fact]
        public void Sink_UsesLiteralHalfUpAndRunningDriftObservations()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    var jpeg = new FramingRulesSubstitute();
                    ReaskingEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification product = EncodeJobsTestData.ProductVideo();

                    ImmutableArray<TimelineInterval> tinyLine;
                    DecodeBackOutcome tiny = EncodedSeries(roots, encoder, time, product, "exec-a", "job-tiny",
                        SinkObservationsTestData.Tiny, out tinyLine);
                    Assert.Equal(4000L, tiny.TimescaleHz);
                    AssertRecordedDurations(SinkObservationsTestData.ProductTinyObserved, tiny,
                        "the tiny-duration row at the product profile");

                    long[] recorded = SinkObservationsTestData.ProductTinyObserved;
                    long recordedTotal = 0, exchangedTotal = 0;
                    var exchanged = (long[])recorded.Clone();
                    exchanged[2] = recorded[3];
                    exchanged[3] = recorded[2];
                    for (int i = 0; i < recorded.Length; i++)
                    {
                        recordedTotal += recorded[i];
                        exchangedTotal += exchanged[i];
                    }
                    Assert.Equal(recordedTotal, exchangedTotal);
                    Assert.NotEqual(exchanged[2], tiny.Samples[2].Duration);
                    Assert.NotEqual(exchanged[3], tiny.Samples[3].Duration);

                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Use twelve quarter-unit durations between two quarter seconds.
                    //◇   Because:    The row shows where accumulated remainder is paid out even though each short
                    //◇               sample rounds to zero alone.
                    ImmutableArray<TimelineInterval> quarterLine;
                    DecodeBackOutcome quarter = EncodedSeries(roots, encoder, time, product, "exec-b",
                        "job-quarter", SinkObservationsTestData.Quarter, out quarterLine);
                    Assert.Equal(4000L, quarter.TimescaleHz);
                    AssertRecordedDurations(SinkObservationsTestData.ProductQuarterObserved, quarter,
                        "the quarter-unit row at the product profile");

                    ImmutableArray<TimelineInterval> jitterLine;
                    DecodeBackOutcome jitter = EncodedSeries(roots, encoder, time, product, "exec-c",
                        "job-jitter", SinkObservationsTestData.Jitter(), out jitterLine);
                    Assert.Equal(4000L, jitter.TimescaleHz);
                    AssertRecordedDurations(SinkObservationsTestData.ProductJitterObserved, jitter,
                        "the jitter row at the product profile");

                    //◆ Scope:
                    //◆   Covers:     Compare the model to the actual product-profile sink rows.
                    //◆   Excludes:   General agreement on other codec profiles.
                    Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(tinyLine, tiny));
                    Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(quarterLine, quarter));
                    Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(jitterLine, jitter));

                    Assert.Equal(EncoderRetirementStatus.Retired,
                        encoder.Retire(Cut(time, 240), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use the independently recorded ShapedLag and ShapedAhead controls.
        //◇   Because:    The last sample must preserve plain half-up rounding in both directions, even when an interior
        //◇               drift correction would change it by one unit.
        [Fact]
        public void Sink_LastSampleKeepsPlainRoundingAtTheProductProfile()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    var jpeg = new FramingRulesSubstitute();
                    ReaskingEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification product = EncodeJobsTestData.ProductVideo();

                    ImmutableArray<TimelineInterval> lagLine;
                    DecodeBackOutcome lag = EncodedSeries(roots, encoder, time, product, "exec-a", "job-lag",
                        SinkObservationsTestData.ShapedLag, out lagLine);
                    Assert.Equal(4000L, lag.TimescaleHz);
                    AssertRecordedDurations(SinkObservationsTestData.ShapedLagObserved, lag,
                        "the lagging shaped row at the product profile");

                    //◆ BoundInference:
                    //◆   From:       The lag case's last 2658604 units at timescale 4000.
                    //◆   Warrants:   1063.4416 units round to literal 1063 rather than the adjacent 1064.
                    int lagLast = SinkObservationsTestData.ShapedLagObserved.Length - 1;
                    Assert.Equal(2658604L, SinkObservationsTestData.ShapedLag[lagLast]);
                    Assert.Equal(1063L, SinkObservationsTestData.ShapedLagObserved[lagLast]);
                    Assert.Equal(1063L, lag.Samples[lagLast].Duration);
                    Assert.NotEqual(1064L, lag.Samples[lagLast].Duration);

                    ImmutableArray<TimelineInterval> aheadLine;
                    DecodeBackOutcome ahead = EncodedSeries(roots, encoder, time, product, "exec-b",
                        "job-ahead", SinkObservationsTestData.ShapedAhead, out aheadLine);
                    Assert.Equal(4000L, ahead.TimescaleHz);
                    AssertRecordedDurations(SinkObservationsTestData.ShapedAheadObserved, ahead,
                        "the leading shaped row at the product profile");

                    //◆ BoundInference:
                    //◆   From:       The ahead case's last 1876386 units at timescale 4000.
                    //◆   Warrants:   750.5544 units round to literal 751 rather than the adjacent 750.
                    int aheadLast = SinkObservationsTestData.ShapedAheadObserved.Length - 1;
                    Assert.Equal(1876386L, SinkObservationsTestData.ShapedAhead[aheadLast]);
                    Assert.Equal(751L, SinkObservationsTestData.ShapedAheadObserved[aheadLast]);
                    Assert.Equal(751L, ahead.Samples[aheadLast].Duration);
                    Assert.NotEqual(750L, ahead.Samples[aheadLast].Duration);

                    Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(lagLine, lag));
                    Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(aheadLine, ahead));

                    Assert.Equal(EncoderRetirementStatus.Retired,
                        encoder.Retire(Cut(time, 240), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use the fifteen-sample DisclosureObservations row, and independently decode planes.
        //◇   Because:    The arrangement is checked against the row before encoding, and its retained regions and
        //◇               thresholds independently judge the rendered markers.
        [Fact]
        public void Disclosures_AreVisibleOnIndependentlyDecodedNv12Samples()
        {
            const long Unit = 2500;
            const int Rows = 15;
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    var jpeg = new FramingRulesSubstitute();
                    ReaskingEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification product = EncodeJobsTestData.ProductVideo();
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();
                    var video = new VideoSpecification(DisclosureObservationsTestData.Width,
                        DisclosureObservationsTestData.Height, 4, product.TargetBitsPerSecond,
                        product.MaxVideoBytes);

                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Use one real flat bright image for shown intervals.
                    //◇   Because:    A uniform image lets the oracle isolate painted bands and cards without evaluating
                    //◇               picture fidelity.
                    const string FrameName = "frames/frame-000000000001.jpg";
                    byte[] frameBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", FrameName), 64, 48,
                        Color.FromArgb(0xE8, 0xE8, 0xE8), Color.FromArgb(0xD0, 0xD0, 0xD0));
                    string digest = OwnedEncoderRootsSetup.Digest(frameBytes);

                    WindowFact[] accepted =
                    {
                        EncodeJobsTestData.Window("w1", "exec-a", 0L, 12000 * Unit,
                            ImmutableArray.Create(EncodeJobsTestData.Gap(4000 * Unit, 8000 * Unit - 1)),
                            EncodeJobsTestData.Frame(0L, FrameName, frameBytes.Length, digest),
                            EncodeJobsTestData.HeldFrame(8000 * Unit, FrameName, frameBytes.Length, digest)),
                        EncodeJobsTestData.Window("w2", "exec-a", 18000 * Unit, 24000 * Unit,
                            ImmutableArray.Create(EncodeJobsTestData.Gap(18000 * Unit, 24000 * Unit - 1)),
                            EncodeJobsTestData.Frame(20000 * Unit, FrameName, frameBytes.Length, digest)),
                        EncodeJobsTestData.Window("w3", "exec-a", 28000 * Unit, 32000 * Unit,
                            ImmutableArray.Create(EncodeJobsTestData.Gap(28000 * Unit, 32000 * Unit - 1)),
                            EncodeJobsTestData.Frame(28000 * Unit, FrameName, frameBytes.Length, digest)),
                        EncodeJobsTestData.Window("w4", "exec-a", 36000 * Unit, 44000 * Unit),
                        EncodeJobsTestData.Window("w5", "exec-a", 40000 * Unit, 48000 * Unit,
                            EncodeJobsTestData.Frame(40000 * Unit, FrameName, frameBytes.Length, digest)),
                        EncodeJobsTestData.Window("w6", "exec-a", 44000 * Unit, 48000 * Unit,
                            EncodeJobsTestData.Frame(44000 * Unit, FrameName, frameBytes.Length, digest)),
                        EncodeJobsTestData.Window("w7", "exec-a", 48000 * Unit, 48000 * Unit),
                        EncodeJobsTestData.Window("w8", "exec-a", 52000 * Unit, 57800 * Unit,
                            EncodeJobsTestData.Frame(52000 * Unit, FrameName, frameBytes.Length, digest)),
                        EncodeJobsTestData.Window("w9", "exec-a", 56000 * Unit, 57800 * Unit,
                            EncodeJobsTestData.Frame(56000 * Unit, FrameName, frameBytes.Length, digest))
                    };
                    //◆ Scope:
                    //◆   Covers:     Check this arrangement supplies the retained row's conditions and decoded output
                    //◆               shows them.
                    //◆   Excludes:   FrameDisclosure policy correctness, which the policy unit checks separately.
                    long[] durations = DisclosureObservationsTestData.Durations();
                    bool[] between = DisclosureObservationsTestData.Between();
                    bool[] gapCard = DisclosureObservationsTestData.GapCard();
                    bool[] heldRow = DisclosureObservationsTestData.Held();
                    bool[] missing = DisclosureObservationsTestData.Missing();
                    bool[] windowEdge = DisclosureObservationsTestData.WindowBoundary();
                    bool[] unestablished = DisclosureObservationsTestData.UnestablishedBoundary();
                    Assert.Equal(Rows, durations.Length);

                    //◆ Invariant:    Use the exact frozen job passed to the encoder for the pre-encode timeline and
                    //◆               disclosure checks, including its attempt-level losses.
                    string scratch = roots.ScratchLocator("attempt-disclosures.mp4");
                    EncodeJob job = EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1",
                        "attempt-1", scratch, video, capture, accepted);

                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Compare each job window's identity, receipt bounds, frame occurrences and extent
                    //◇               count.
                    //◇   Because:    ImmutableArray identity follows backing storage and would reject equivalent
                    //◇               snapshots for the wrong reason.
                    Assert.Equal(accepted.Length, job.Windows.Length);
                    for (int i = 0; i < accepted.Length; i++)
                    {
                        WindowFact arranged = accepted[i];
                        WindowFact frozen = job.Windows[i];
                        string carried = "frozen window " + i;
                        Assert.Equal(arranged.WindowId, frozen.WindowId);
                        Assert.True(arranged.From.ReceiptTick == frozen.From.ReceiptTick
                            && arranged.To.ReceiptTick == frozen.To.ReceiptTick, carried + " is bounded "
                            + frozen.From.ReceiptTick + ".." + frozen.To.ReceiptTick + " instead of the "
                            + "arranged " + arranged.From.ReceiptTick + ".." + arranged.To.ReceiptTick);
                        Assert.Equal(arranged.Frames.Length, frozen.Frames.Length);
                        for (int f = 0; f < arranged.Frames.Length; f++)
                            Assert.Equal(arranged.Frames[f].Identity, frozen.Frames[f].Identity);
                        Assert.Equal(arranged.Missing.Length, frozen.Missing.Length);
                    }
                    Assert.False(job.Losses.IsDefault);
                    Assert.True(job.Losses.IsEmpty);

                    ImmutableArray<TimelineInterval> represented = EncodeTimeline.Represented(job.Windows);
                    Assert.Equal(Rows, represented.Length);
                    ImmutableArray<bool> firstOf = FrameDisclosure.FirstOfWindow(represented);
                    var shown = new Disclosures[Rows];
                    for (int i = 0; i < Rows; i++)
                    {
                        TimelineInterval interval = represented[i];
                        shown[i] = FrameDisclosure.For(interval, job.Windows, job.Losses, firstOf[i]);
                        string at = "arranged interval " + i;
                        Assert.True(interval.End - interval.Start == durations[i] * Unit, at + " spans "
                            + (interval.End - interval.Start) + " units instead of the row's own "
                            + durations[i] * Unit);
                        Assert.True((shown[i].Card == DisclosureCard.Between) == between[i], at
                            + " discloses card " + shown[i].Card + " against a recorded between of " + between[i]);
                        Assert.True((shown[i].Card == DisclosureCard.Gap) == gapCard[i], at
                            + " discloses card " + shown[i].Card + " against a recorded gap of " + gapCard[i]);
                        Assert.True(shown[i].HeldBorder == heldRow[i], at + " discloses held "
                            + shown[i].HeldBorder + " against the recorded " + heldRow[i]);
                        Assert.True(shown[i].MissingBand == missing[i], at + " discloses missing "
                            + shown[i].MissingBand + " against the recorded " + missing[i]);
                        Assert.True((shown[i].Boundary == DisclosureBoundary.Window) == windowEdge[i], at
                            + " discloses boundary " + shown[i].Boundary + " against a recorded window edge of "
                            + windowEdge[i]);
                        Assert.True((shown[i].Boundary == DisclosureBoundary.Unestablished) == unestablished[i],
                            at + " discloses boundary " + shown[i].Boundary
                            + " against a recorded unestablished edge of " + unestablished[i]);
                        Assert.False(shown[i].UnestablishedSelection, at + " discloses an image-selection "
                            + "uncertainty the recorded row does not carry");
                    }

                    EncodeOutcome opened = encoder.Begin(job, Cut(time, 240), CancellationToken.None,
                        out IEncodeSession session);
                    Assert.True(opened.Status == EncodeStatus.Started, "the disclosure course did not open: "
                        + opened.Status + "; Failure=" + (opened.Failure ?? "(none)"));
                    EncodeSlice written = session.EncodeFor(TimeSpan.FromSeconds(120), Cut(time, 240),
                        CancellationToken.None);
                    Assert.True(written.AllFramesWritten, "the fifteen-interval course wrote only "
                        + written.FramesWritten + " with status " + written.Status);
                    Assert.Equal(EncodeStatus.Finalized,
                        session.Finalize(Cut(time, 240), CancellationToken.None).Status);

                    Assert.Equal(9, jpeg.Calls().Length);

                    DecodeBackOutcome decoded = encoder.DecodeBack(ScratchTarget(roots, "exec-a", scratch),
                        Rows, Cut(time, 240), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Decoded, decoded.Status);
                    Assert.Equal(4000L, decoded.TimescaleHz);
                    AssertRecordedDurations(durations, decoded, "the fifteen-sample disclosure row");

                    DecodedNv12 planes = roots.OwnedDecoder().Decode(scratch, Rows + 2);
                    Assert.Equal(Rows, planes.Frames.Count);
                    Assert.True(planes.VisibleWidth >= DisclosureObservationsTestData.Width
                        && planes.VisibleHeight >= DisclosureObservationsTestData.Height,
                        "the decoder's visible region cannot contain this row's own frame; " + planes.Observed);

                    //◆ BoundInference:
                    //◆   From:       Independent measurements at the retained center, left edge, top band and bottom
                    //◆               band.
                    //◆   Warrants:   They identify cards or footage, held perimeter, missing coverage and boundary
                    //◆               type. Check each condition in both directions.
                    for (int i = 0; i < Rows; i++)
                    {
                        byte[] frame = planes.Frames[i];
                        string at = "sample " + i;
                        double centre = planes.Luma(frame, DisclosureObservationsTestData.CentreXFrom,
                            DisclosureObservationsTestData.CentreXTo, DisclosureObservationsTestData.CentreYFrom,
                            DisclosureObservationsTestData.CentreYTo);
                        double borderU = planes.Chroma(frame, DisclosureObservationsTestData.BorderPlane,
                            DisclosureObservationsTestData.BorderXFrom, DisclosureObservationsTestData.BorderXTo,
                            DisclosureObservationsTestData.BorderYFrom, DisclosureObservationsTestData.BorderYTo);
                        double topV = planes.Chroma(frame, DisclosureObservationsTestData.TopPlane,
                            DisclosureObservationsTestData.TopXFrom, DisclosureObservationsTestData.TopXTo,
                            DisclosureObservationsTestData.TopYFrom, DisclosureObservationsTestData.TopYTo);
                        double bottomU = planes.Chroma(frame, 0, DisclosureObservationsTestData.BottomXFrom,
                            DisclosureObservationsTestData.BottomXTo,
                            DisclosureObservationsTestData.BottomYFrom, DisclosureObservationsTestData.BottomYTo);
                        double bottomV = planes.Chroma(frame, 1, DisclosureObservationsTestData.BottomXFrom,
                            DisclosureObservationsTestData.BottomXTo,
                            DisclosureObservationsTestData.BottomYFrom, DisclosureObservationsTestData.BottomYTo);
                        if (between[i])
                            Assert.True(centre < DisclosureObservationsTestData.BetweenYBelow, at
                                + " shows centre luma " + centre + " where the recorded unrequested card is below "
                                + DisclosureObservationsTestData.BetweenYBelow);
                        else if (gapCard[i])
                            Assert.True(centre >= DisclosureObservationsTestData.BetweenYBelow
                                && centre < DisclosureObservationsTestData.GapYBelow, at + " shows centre luma "
                                + centre + " where the recorded no-footage card lies between "
                                + DisclosureObservationsTestData.BetweenYBelow + " and "
                                + DisclosureObservationsTestData.GapYBelow);
                        else
                            Assert.True(centre >= DisclosureObservationsTestData.GapYBelow, at
                                + " shows centre luma " + centre + " where an accepted image is at or above "
                                + DisclosureObservationsTestData.GapYBelow);
                        Assert.True(heldRow[i]
                            ? borderU < DisclosureObservationsTestData.HeldUBelow
                            : borderU >= DisclosureObservationsTestData.HeldUBelow, at + " shows border U "
                            + borderU + " against a recorded held perimeter of " + heldRow[i]);
                        Assert.True(missing[i]
                            ? topV > DisclosureObservationsTestData.MissingVAbove
                            : topV <= DisclosureObservationsTestData.MissingVAbove, at + " shows top V " + topV
                            + " against a recorded missing band of " + missing[i]);
                        if (windowEdge[i])
                            Assert.True(bottomU > DisclosureObservationsTestData.WindowUAbove
                                && bottomV < DisclosureObservationsTestData.WindowVBelow, at
                                + " shows bottom U " + bottomU + " and V " + bottomV
                                + " where the recorded window edge is above "
                                + DisclosureObservationsTestData.WindowUAbove + " and below "
                                + DisclosureObservationsTestData.WindowVBelow);
                        else if (unestablished[i])
                            Assert.True(bottomV > DisclosureObservationsTestData.UnestablishedVAbove, at
                                + " shows bottom V " + bottomV
                                + " where the recorded unestablished edge is above "
                                + DisclosureObservationsTestData.UnestablishedVAbove);
                        else
                            Assert.True(bottomU <= DisclosureObservationsTestData.WindowUAbove
                                && bottomV <= DisclosureObservationsTestData.UnestablishedVAbove, at
                                + " shows bottom U " + bottomU + " and V " + bottomV
                                + " where this row records no boundary band at all");
                    }

                    Assert.Equal(frameBytes, File.ReadAllBytes(roots.InExecution("exec-a", FrameName)));
                    Assert.Equal(EncoderRetirementStatus.Retired,
                        encoder.Retire(Cut(time, 240), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◆ Scope:        Observe attempt-level loss disclosure with real footage and no window-level Missing extents.
        [Fact]
        public void Disclosures_PaintTheEncodeJobsOwnLossSpan_WhileTheWindowCarriesNoMissingAndHealthyFootageStaysClear()
        {
            const long Unit = 2500;
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    var jpeg = new FramingRulesSubstitute();
                    ReaskingEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification product = EncodeJobsTestData.ProductVideo();
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();
                    var video = new VideoSpecification(DisclosureObservationsTestData.Width,
                        DisclosureObservationsTestData.Height, 4, product.TargetBitsPerSecond, product.MaxVideoBytes);

                    const string FrameName = "frames/frame-000000000001.jpg";
                    byte[] frameBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", FrameName), 64, 48,
                        Color.FromArgb(0xE8, 0xE8, 0xE8), Color.FromArgb(0xD0, 0xD0, 0xD0));
                    string digest = OwnedEncoderRootsSetup.Digest(frameBytes);

                    WindowFact window = EncodeJobsTestData.Window("w1", "exec-a", 0L, 24000 * Unit,
                        EncodeJobsTestData.Frame(0L, FrameName, frameBytes.Length, digest),
                        EncodeJobsTestData.Frame(12000 * Unit, FrameName, frameBytes.Length, digest));
                    Assert.Empty(window.Missing);
                    ImmutableArray<MissingExtent> losses =
                        ImmutableArray.Create(EncodeJobsTestData.Gap(12000 * Unit, 24000 * Unit - 1));

                    ImmutableArray<TimelineInterval> represented =
                        EncodeTimeline.Represented(ImmutableArray.Create(window));
                    Assert.Equal(2, represented.Length);
                    Assert.All(represented, interval => Assert.Equal(TimelineSegment.Frame, interval.Segment));

                    string scratch = roots.ScratchLocator("attempt-losses.mp4");
                    EncodeJob job = EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1",
                        "attempt-1", scratch, video, capture, losses, window);
                    Assert.Equal(losses, job.Losses);

                    IEncodeSession session;
                    EncodeOutcome opened = encoder.Begin(job, Cut(time, 120), CancellationToken.None, out session);
                    Assert.True(opened.Status == EncodeStatus.Started, "the loss-disclosure course did not open: "
                        + opened.Status + "; Failure=" + (opened.Failure ?? "(none)"));
                    EncodeSlice written = session.EncodeFor(TimeSpan.FromSeconds(90), Cut(time, 120),
                        CancellationToken.None);
                    Assert.True(written.AllFramesWritten, "the two-interval course wrote only "
                        + written.FramesWritten + " with status " + written.Status);
                    Assert.Equal(EncodeStatus.Finalized, session.Finalize(Cut(time, 120), CancellationToken.None).Status);

                    Assert.Equal(2, jpeg.Calls().Length);

                    DecodeBackOutcome decoded = encoder.DecodeBack(ScratchTarget(roots, "exec-a", scratch),
                        3, Cut(time, 120), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Decoded, decoded.Status);

                    DecodedNv12 planes = roots.OwnedDecoder().Decode(scratch, 4);
                    Assert.Equal(3, planes.Frames.Count);
                    Assert.True(planes.VisibleWidth >= DisclosureObservationsTestData.Width
                        && planes.VisibleHeight >= DisclosureObservationsTestData.Height,
                        "the decoder's visible region cannot contain this row's own frame; " + planes.Observed);

                    double healthyTopV = planes.Chroma(planes.Frames[0], DisclosureObservationsTestData.TopPlane,
                        DisclosureObservationsTestData.TopXFrom, DisclosureObservationsTestData.TopXTo,
                        DisclosureObservationsTestData.TopYFrom, DisclosureObservationsTestData.TopYTo);
                    Assert.True(healthyTopV <= DisclosureObservationsTestData.MissingVAbove,
                        "the first interval carries no authored loss at all and must show no Missing band; "
                        + "top V was " + healthyTopV);

                    for (int i = 1; i < planes.Frames.Count; i++)
                    {
                        double lossTopV = planes.Chroma(planes.Frames[i], DisclosureObservationsTestData.TopPlane,
                            DisclosureObservationsTestData.TopXFrom, DisclosureObservationsTestData.TopXTo,
                            DisclosureObservationsTestData.TopYFrom, DisclosureObservationsTestData.TopYTo);
                        Assert.True(lossTopV > DisclosureObservationsTestData.MissingVAbove,
                            "the last interval and its closing sample must show the authored Missing band; top V was "
                            + lossTopV);
                    }

                    Assert.Equal(EncoderRetirementStatus.Retired,
                        encoder.Retire(Cut(time, 120), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use an attempt-level envelope strictly inside the middle of three represented footage
        //◇               intervals.
        //◇   Because:    Only the reached interval warns, while both neighbors stay clear. The center distinguishes
        //◇               visible footage from either card, including on the warned interval.
        [Fact]
        public void Disclosures_ANonalignedLossWarnsOnlyTheIntervalsItReaches_WhileItsOwnFootageStillDecodes()
        {
            const long Unit = 2500;
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    var jpeg = new FramingRulesSubstitute();
                    ReaskingEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification product = EncodeJobsTestData.ProductVideo();
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();
                    var video = new VideoSpecification(DisclosureObservationsTestData.Width,
                        DisclosureObservationsTestData.Height, 4, product.TargetBitsPerSecond, product.MaxVideoBytes);

                    const string FrameName = "frames/frame-000000000001.jpg";
                    byte[] frameBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", FrameName), 64, 48,
                        Color.FromArgb(0xE8, 0xE8, 0xE8), Color.FromArgb(0xD0, 0xD0, 0xD0));
                    string digest = OwnedEncoderRootsSetup.Digest(frameBytes);

                    WindowFact window = EncodeJobsTestData.Window("w1", "exec-a", 0L, 24000 * Unit,
                        EncodeJobsTestData.Frame(0L, FrameName, frameBytes.Length, digest),
                        EncodeJobsTestData.Frame(8000 * Unit, FrameName, frameBytes.Length, digest),
                        EncodeJobsTestData.Frame(16000 * Unit, FrameName, frameBytes.Length, digest));
                    Assert.Empty(window.Missing);
                    ImmutableArray<MissingExtent> losses =
                        ImmutableArray.Create(EncodeJobsTestData.Gap(10000 * Unit, 14000 * Unit));

                    ImmutableArray<TimelineInterval> represented =
                        EncodeTimeline.Represented(ImmutableArray.Create(window));
                    Assert.Equal(3, represented.Length);
                    Assert.All(represented, interval => Assert.Equal(TimelineSegment.Frame, interval.Segment));
                    Assert.True(represented[1].Start < 10000 * Unit && 14000 * Unit < represented[1].End,
                        "this envelope must lie strictly inside the middle interval for the case to be about "
                        + "nonalignment at all; it spans " + represented[1].Start + ".." + represented[1].End);

                    string scratch = roots.ScratchLocator("attempt-nonaligned.mp4");
                    EncodeJob job = EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1",
                        "attempt-1", scratch, video, capture, losses, window);
                    Assert.Equal(losses, job.Losses);

                    IEncodeSession session;
                    EncodeOutcome opened = encoder.Begin(job, Cut(time, 120), CancellationToken.None, out session);
                    Assert.True(opened.Status == EncodeStatus.Started, "the nonaligned-loss course did not "
                        + "open: " + opened.Status + "; Failure=" + (opened.Failure ?? "(none)"));
                    EncodeSlice written = session.EncodeFor(TimeSpan.FromSeconds(90), Cut(time, 120),
                        CancellationToken.None);
                    Assert.True(written.AllFramesWritten, "the three-interval course wrote only "
                        + written.FramesWritten + " with status " + written.Status);
                    Assert.Equal(EncodeStatus.Finalized,
                        session.Finalize(Cut(time, 120), CancellationToken.None).Status);

                    Assert.Equal(3, jpeg.Calls().Length);

                    DecodeBackOutcome decoded = encoder.DecodeBack(ScratchTarget(roots, "exec-a", scratch),
                        4, Cut(time, 120), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Decoded, decoded.Status);

                    DecodedNv12 planes = roots.OwnedDecoder().Decode(scratch, 5);
                    Assert.Equal(4, planes.Frames.Count);
                    Assert.True(planes.VisibleWidth >= DisclosureObservationsTestData.Width
                        && planes.VisibleHeight >= DisclosureObservationsTestData.Height,
                        "the decoder's visible region cannot contain this row's own frame; " + planes.Observed);

                    //◆ BoundInference:
                    //◆   From:       An independently decoded center reading in the recorded footage range.
                    //◆   Warrants:   Visible footage as opposed to either card.
                    //◆   LeavesOpen: Identity of the source image. Exact byte binding is a separate case.
                    for (int i = 0; i < planes.Frames.Count; i++)
                    {
                        byte[] frame = planes.Frames[i];
                        string at = "sample " + i;
                        double topV = planes.Chroma(frame, DisclosureObservationsTestData.TopPlane,
                            DisclosureObservationsTestData.TopXFrom, DisclosureObservationsTestData.TopXTo,
                            DisclosureObservationsTestData.TopYFrom, DisclosureObservationsTestData.TopYTo);
                        bool reached = i == 1;
                        Assert.True(reached
                            ? topV > DisclosureObservationsTestData.MissingVAbove
                            : topV <= DisclosureObservationsTestData.MissingVAbove, at + " shows top V " + topV
                            + " against an envelope that " + (reached ? "reaches" : "does not reach")
                            + " this interval; the warning may not spread beyond its own reach");
                        double centre = planes.Luma(frame, DisclosureObservationsTestData.CentreXFrom,
                            DisclosureObservationsTestData.CentreXTo, DisclosureObservationsTestData.CentreYFrom,
                            DisclosureObservationsTestData.CentreYTo);
                        Assert.True(centre >= DisclosureObservationsTestData.GapYBelow, at + " shows centre "
                            + "luma " + centre + " where shown footage must be at or above "
                            + DisclosureObservationsTestData.GapYBelow + ": a warned span still displays "
                            + "footage and is never replaced by a card");
                    }

                    Assert.Equal(EncoderRetirementStatus.Retired,
                        encoder.Retire(Cut(time, 120), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     FailureWindows.Derived and FrameBuffer's selected lead-in extent.
        //◇   Fact:       The derived window From has SourceKnown false and SourceTick zero. Lead-in Missing reuses that
        //◇               bound and ends at the first frame's own source-known Represented point.
        private static WindowFact LeadInGapWindow(string executionId, long windowTo, FrameReference frame)
        {
            var from = EncodeJobsTestData.DerivedPoint(0L);
            var missing = ImmutableArray.Create(new MissingExtent(from, frame.Represented,
                "no borrowable frame covers this window's lead-in"));
            return new WindowFact("w1", new CommandReference(executionId, "admission-1", 1),
                TriggerClass.BlockingFailure,
                new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required,
                    TriggerClass.BlockingFailure),
                "profile-test", from, EncodeJobsTestData.Point(windowTo), false, from,
                ImmutableArray.Create(frame), missing);
        }

        //◆ Scope:
        //◆   Covers:     Reconstruct the producer's lead-in shape and require a complete encode, exact decoded timing,
        //◆               healthy reuse of the same owner and retirement.
        //◆   Excludes:   A capture-to-encoder producer join. This case reconstructs that owner's shape independently.
        [Fact]
        public void Encode_TheRealLeadInGapShape_WritesEveryRepresentedIntervalAndDecodesWithMatchingTiming()
        {
            const long Unit = 2500;
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    var jpeg = new FramingRulesSubstitute();
                    ReaskingEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification product = EncodeJobsTestData.ProductVideo();
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();
                    var video = new VideoSpecification(DisclosureObservationsTestData.Width,
                        DisclosureObservationsTestData.Height, 4, product.TargetBitsPerSecond,
                        product.MaxVideoBytes);

                    const string FrameName = "frames/frame-000000000001.jpg";
                    byte[] frameBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", FrameName), 64, 48,
                        Color.FromArgb(0xE8, 0xE8, 0xE8), Color.FromArgb(0xD0, 0xD0, 0xD0));
                    string digest = OwnedEncoderRootsSetup.Digest(frameBytes);
                    FrameReference frame = EncodeJobsTestData.Frame(12000 * Unit, FrameName, frameBytes.Length,
                        digest);
                    WindowFact window = LeadInGapWindow("exec-a", 24000 * Unit, frame);

                    Assert.False(window.From.SourceKnown, "the arranged window bound is not the derived "
                        + "producer bound this case exists for");
                    Assert.True(frame.Represented.SourceKnown, "the arranged frame point is not the "
                        + "established selected point this case exists for");
                    Assert.Equal(window.From.ReceiptTick, window.Missing[0].From.ReceiptTick);
                    Assert.Equal(frame.Represented.ReceiptTick, window.Missing[0].To.ReceiptTick);

                    ImmutableArray<TimelineInterval> represented =
                        EncodeTimeline.Represented(ImmutableArray.Create(window));
                    Assert.Equal(3, represented.Length);
                    Assert.Equal(TimelineSegment.Gap, represented[0].Segment);
                    Assert.Equal(0L, represented[0].Start);
                    Assert.Equal(12000 * Unit, represented[0].End);
                    Assert.Equal(TimelineSegment.Frame, represented[1].Segment);
                    Assert.Equal(12000 * Unit, represented[1].Start);
                    Assert.Equal(12000 * Unit + 1, represented[1].End);
                    Assert.Equal(TimelineSegment.Frame, represented[2].Segment);
                    Assert.Equal(12000 * Unit + 1, represented[2].Start);
                    Assert.Equal(24000 * Unit, represented[2].End);

                    string scratch = roots.ScratchLocator("attempt-leadin.mp4");
                    EncodeJob job = EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1",
                        "attempt-1", scratch, video, capture, window);

                    IEncodeSession session;
                    EncodeOutcome opened = encoder.Begin(job, Cut(time, 120), CancellationToken.None, out session);
                    Assert.True(opened.Status == EncodeStatus.Started, "the real lead-in shape was refused "
                        + "before any native work: " + opened.Status + "; Failure=" + (opened.Failure ?? "(none)"));

                    EncodeSlice written = session.EncodeFor(TimeSpan.FromSeconds(90), Cut(time, 120),
                        CancellationToken.None);
                    Assert.True(written.AllFramesWritten, "the three-interval lead-in course wrote only "
                        + written.FramesWritten + " of them, with status " + written.Status + "; a supported "
                        + "accepted shape owes its whole represented timeline");
                    Assert.Equal(represented.Length, written.FramesWritten);
                    Assert.Equal(EncodeStatus.Finalized,
                        session.Finalize(Cut(time, 120), CancellationToken.None).Status);

                    Assert.Equal(2, jpeg.Calls().Length);

                    DecodeBackOutcome decoded = encoder.DecodeBack(ScratchTarget(roots, "exec-a", scratch),
                        4, Cut(time, 120), CancellationToken.None);
                    Assert.True(decoded.Status == DecodeBackStatus.Decoded, "the real lead-in output did not "
                        + "read back: " + decoded.Status + "; DecodedFrames=" + decoded.DecodedFrames
                        + "; NativeCall=" + (decoded.NativeCall ?? "(none)"));
                    Assert.Equal(4, decoded.DecodedFrames);
                    Assert.Equal(4, decoded.Samples.Length);
                    Assert.Equal(4000L, decoded.TimescaleHz);

                    //◆ BoundInference:
                    //◆   From:       The literal lead-in sequence at timescale 4000.
                    //◆   Warrants:   Three seconds, a one-tick interval quantized to zero duration, then the remainder.
                    //◆               The zero-duration interval and its successor share presentation.
                    Assert.Equal(0L, decoded.Samples[1].Duration);
                    Assert.Equal(12000L, decoded.Samples[0].Duration);
                    Assert.Equal(decoded.Samples[0].Duration, decoded.Samples[1].Presentation);
                    Assert.Equal(decoded.Samples[1].Presentation, decoded.Samples[2].Presentation);
                    Assert.Equal(23000L, decoded.Samples[3].Presentation);
                    Assert.Equal(1000L, decoded.Samples[3].Duration);
                    Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(represented, decoded, 2500000));

                    ImmutableArray<TimelineInterval> following;
                    DecodeBackOutcome after = EncodedSeries(roots, encoder, time, video, "exec-b", "job-after",
                        new[] { 12000 * Unit, 1000 * Unit }, out following);
                    Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(following, after));

                    Assert.Equal(EncoderRetirementStatus.Retired,
                        encoder.Retire(Cut(time, 240), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◆ Scope:        Observe actual held-frame and gap timing with exact case-owned JPEG bindings.
        [Fact]
        public void Encode_RealJpegFramesHeldAndGapFinalizeAndDecodeWithExactSourceBindings()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    var jpeg = new FramingRulesSubstitute();
                    ReaskingEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification video = EncodeJobsTestData.ProductVideo();
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();

                    const string FirstName = "frames/frame-000000000001.jpg";
                    const string SecondName = "frames/frame-000000000002.jpg";
                    byte[] firstBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", FirstName), 64, 48,
                        Color.FromArgb(0x20, 0x80, 0xC0), Color.FromArgb(0xC0, 0x40, 0x20));
                    byte[] secondBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", SecondName), 64, 48,
                        Color.FromArgb(0x30, 0xA0, 0x40), Color.FromArgb(0x80, 0x20, 0xB0));
                    Assert.True(firstBytes.Length <= capture.MaxJpegBytes);
                    Assert.True(secondBytes.Length <= capture.MaxJpegBytes);

                    FrameReference observed = EncodeJobsTestData.Frame(2500000L, FirstName, firstBytes.Length,
                        OwnedEncoderRootsSetup.Digest(firstBytes));
                    FrameReference heldFrame = EncodeJobsTestData.HeldFrame(5000000L, SecondName, secondBytes.Length,
                        OwnedEncoderRootsSetup.Digest(secondBytes));
                    WindowFact window = EncodeJobsTestData.Window("w1", "exec-a", 0L, 7500000L, observed, heldFrame);
                    ImmutableArray<TimelineInterval> represented =
                        EncodeTimeline.Represented(ImmutableArray.Create(window));
                    Assert.Equal(3, represented.Length);
                    Assert.Equal(TimelineSegment.Gap, represented[0].Segment);
                    Assert.Equal(TimelineSegment.Frame, represented[1].Segment);
                    Assert.True(represented[2].Held);

                    string scratch = roots.ScratchLocator("attempt-1.mp4");
                    EncodeJob job = EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1", "attempt-1",
                        scratch, video, capture, window);

                    IEncodeSession session;
                    EncodeOutcome opened = encoder.Begin(job, Cut(time, 120), CancellationToken.None, out session);
                    Assert.Equal(EncodeStatus.Started, opened.Status);
                    Assert.NotNull(session);

                    EncodeSlice written = session.EncodeFor(TimeSpan.FromSeconds(90), Cut(time, 120), CancellationToken.None);
                    Assert.Equal(EncodeStatus.Started, written.Status);
                    Assert.Equal(represented.Length, written.FramesWritten);
                    Assert.True(written.AllFramesWritten);

                    EncodeOutcome finalized = session.Finalize(Cut(time, 120), CancellationToken.None);
                    Assert.Equal(EncodeStatus.Finalized, finalized.Status);
                    Assert.Equal(scratch, finalized.ScratchLocator);
                    Assert.Null(finalized.Failure);

                    //◆ BoundInference:
                    //◆   From:       The captured framing calls.
                    //◆   Warrants:   Both accepted frames arrived whole, in order and against frozen capture bounds.
                    //◆               The gap read no frame.
                    FramingRulesSubstitute.Submitted[] submitted = jpeg.Calls();
                    Assert.Equal(2, submitted.Length);
                    Assert.Equal(firstBytes.Length, submitted[0].Length);
                    Assert.Equal(secondBytes.Length, submitted[1].Length);
                    foreach (FramingRulesSubstitute.Submitted call in submitted)
                    {
                        Assert.Equal(0xFF, call.First);
                        Assert.Equal(0xD8, call.Second);
                        Assert.Equal(capture.MaxJpegBytes, call.MaxBytes);
                        Assert.Equal(capture.FrameWidth, call.MaxWidth);
                        Assert.Equal(capture.FrameHeight, call.MaxHeight);
                    }

                    Assert.Equal(firstBytes, File.ReadAllBytes(roots.InExecution("exec-a", FirstName)));
                    Assert.Equal(secondBytes, File.ReadAllBytes(roots.InExecution("exec-a", SecondName)));

                    //◆ Scope:
                    //◆   Covers:     Use an independently started decoder and independently recomputed length and
                    //◆               digest to judge the produced output.
                    //◆   Excludes:   Exact visible-region pixels. This case needs self-consistent geometry that can
                    //◆               contain the product frame.
                    byte[] producedBytes = File.ReadAllBytes(scratch);
                    DecodedNv12 independent = roots.OwnedDecoder().Decode(scratch, represented.Length + 2);
                    Assert.Equal(represented.Length, independent.Frames.Count);
                    Assert.True(independent.CodedWidth >= video.Width && independent.CodedHeight >= video.Height,
                        "the decoder's own coded frame cannot contain the requested one; " + independent.Observed);
                    Assert.True(independent.Stride >= independent.CodedWidth, independent.Observed);
                    Assert.True(independent.VisibleLeft + independent.VisibleWidth <= independent.CodedWidth
                        && independent.VisibleTop + independent.VisibleHeight <= independent.CodedHeight,
                        "the decoder's visible region does not lie inside its own coded frame; " + independent.Observed);
                    foreach (byte[] frame in independent.Frames)
                        Assert.Equal((long)independent.Stride * independent.CodedHeight * 3 / 2, (long)frame.Length);

                    var target = new VideoDecodeTarget(new ExecutionBinding(roots.SourceRoot, "exec-a", "act-1"),
                        "job-1", "attempt-1", VideoFileLocation.Scratch, scratch);
                    DecodeBackOutcome decoded = encoder.DecodeBack(target, represented.Length, Cut(time, 120), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Decoded, decoded.Status);
                    Assert.Equal(independent.Frames.Count, decoded.DecodedFrames);
                    Assert.NotNull(decoded.Binding);
                    Assert.Equal((long)producedBytes.Length, decoded.Binding.Length);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(producedBytes), decoded.Binding.Sha256);
                    Assert.True(decoded.TimescaleHz > 0);
                    Assert.Equal(represented.Length, decoded.Samples.Length);

                    Assert.Equal(producedBytes, File.ReadAllBytes(scratch));
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◆ Scope:        Distinguish exact decode, excess samples, malformed container, missing file and
        //◆               execution-scoped lookup, then decode the healthy file again.
        [Fact]
        public void DecodeBack_ExcessCountGarbageAbsentAndForeignCandidatesStayDistinct()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    var jpeg = new FramingRulesSubstitute();
                    ReaskingEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification video = EncodeJobsTestData.ProductVideo();
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();

                    const string FirstName = "frames/frame-000000000001.jpg";
                    const string SecondName = "frames/frame-000000000002.jpg";
                    byte[] firstBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", FirstName), 64, 48,
                        Color.FromArgb(0x20, 0x80, 0xC0), Color.FromArgb(0xC0, 0x40, 0x20));
                    byte[] secondBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", SecondName), 64, 48,
                        Color.FromArgb(0x30, 0xA0, 0x40), Color.FromArgb(0x80, 0x20, 0xB0));
                    byte[] otherBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-b", FirstName), 64, 48,
                        Color.FromArgb(0x48, 0xB8, 0x38), Color.FromArgb(0x98, 0x28, 0xA8));
                    WindowFact ownWindow = EncodeJobsTestData.Window("w1", "exec-a", 0L, 7500000L,
                        EncodeJobsTestData.Frame(2500000L, FirstName, firstBytes.Length,
                            OwnedEncoderRootsSetup.Digest(firstBytes)),
                        EncodeJobsTestData.HeldFrame(5000000L, SecondName, secondBytes.Length,
                            OwnedEncoderRootsSetup.Digest(secondBytes)));
                    WindowFact otherWindow = EncodeJobsTestData.Window("w1", "exec-b", 0L, 2500000L,
                        EncodeJobsTestData.Frame(0L, FirstName, otherBytes.Length,
                            OwnedEncoderRootsSetup.Digest(otherBytes)));
                    ImmutableArray<TimelineInterval> own =
                        EncodeTimeline.Represented(ImmutableArray.Create(ownWindow));
                    Assert.Equal(3, own.Length);
                    Assert.Equal(1, EncodeTimeline.Represented(ImmutableArray.Create(otherWindow)).Length);

                    string ownScratch = roots.ScratchLocator("attempt-own.mp4");
                    string otherScratch = roots.ScratchLocator("attempt-other.mp4");
                    byte[] ownProduced = Produced(encoder, time, EncodeJobsTestData.Job(roots.SourceRoot,
                        "exec-a", "act-1", "job-1", "attempt-1", ownScratch, video, capture, ownWindow));
                    Produced(encoder, time, EncodeJobsTestData.Job(roots.SourceRoot,
                        "exec-b", "act-1", "job-1", "attempt-1", otherScratch, video, capture, otherWindow));

                    Assert.Equal(3, roots.OwnedDecoder().Decode(ownScratch, 5).Frames.Count);
                    Assert.Equal(1, roots.OwnedDecoder().Decode(otherScratch, 3).Frames.Count);

                    DecodeBackOutcome decoded = encoder.DecodeBack(ScratchTarget(roots, "exec-a", ownScratch), 3,
                        Cut(time, 120), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Decoded, decoded.Status);
                    Assert.Equal(3, decoded.DecodedFrames);
                    Assert.Equal((long)ownProduced.Length, decoded.Binding.Length);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(ownProduced), decoded.Binding.Sha256);
                    Assert.Equal(3, decoded.Samples.Length);
                    Assert.True(decoded.TimescaleHz > 0);

                    DecodeBackOutcome excess = encoder.DecodeBack(ScratchTarget(roots, "exec-a", ownScratch), 2,
                        Cut(time, 120), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.ExcessSamples, excess.Status);
                    Assert.Equal(3, excess.DecodedFrames);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(ownProduced), excess.Binding.Sha256);

                    //◆ BoundInference:
                    //◆   From:       A malformed first box that cannot fit the file.
                    //◆   Warrants:   Undecodable with its independently established binding and no invented provider
                    //◆               cause.
                    var garbageBytes = new byte[16];
                    for (int i = 0; i < garbageBytes.Length; i++) garbageBytes[i] = 0xFF;
                    string garbage = roots.WriteOwnedFile(roots.ScratchLocator("garbage.mp4"), garbageBytes);
                    DecodeBackOutcome undecodable = encoder.DecodeBack(ScratchTarget(roots, "exec-a", garbage), 3,
                        Cut(time, 120), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Undecodable, undecodable.Status);
                    Assert.Equal(0, undecodable.DecodedFrames);
                    Assert.Equal((long)garbageBytes.Length, undecodable.Binding.Length);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(garbageBytes), undecodable.Binding.Sha256);
                    Assert.Null(undecodable.NativeCall);
                    Assert.False(undecodable.NativeHResult.HasValue);
                    Assert.True(undecodable.Samples.IsDefault);

                    //◆ BoundInference:
                    //◆   From:       The open of a correctly scoped name that was never written.
                    //◆   Warrants:   Unavailable with no binding and the actual managed not-found cause.
                    string absent = roots.ScratchLocator("never-written.mp4");
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(absent));
                    DecodeBackOutcome unavailable = encoder.DecodeBack(ScratchTarget(roots, "exec-a", absent), 3,
                        Cut(time, 120), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Unavailable, unavailable.Status);
                    Assert.Null(unavailable.Binding);
                    Assert.Equal(0, unavailable.DecodedFrames);
                    Assert.Equal("managed file I/O: open the named file for reading", unavailable.NativeCall);
                    Assert.True(unavailable.NativeHResult.HasValue, "the not-found refusal carried no HResult");
                    Assert.Equal(2, unavailable.NativeHResult.Value & 0xFFFF);
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(absent));

                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Publish separate real outputs under one relative spelling in two executions.
                    //◇   Because:    Distinct counts and digests identify each target's own bytes.
                    const string PublishedName = "videos/out.mp4";
                    byte[] publishedOwn = Published(roots, "exec-a", PublishedName, ownScratch);
                    byte[] publishedOther = Published(roots, "exec-b", PublishedName, otherScratch);
                    Assert.NotEqual(OwnedEncoderRootsSetup.Digest(publishedOwn),
                        OwnedEncoderRootsSetup.Digest(publishedOther));
                    DecodeBackOutcome here = encoder.DecodeBack(PublishedTarget(roots, "exec-a", PublishedName), 3,
                        Cut(time, 120), CancellationToken.None);
                    DecodeBackOutcome elsewhere = encoder.DecodeBack(PublishedTarget(roots, "exec-b",
                        PublishedName), 1, Cut(time, 120), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Decoded, here.Status);
                    Assert.Equal(3, here.DecodedFrames);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(publishedOwn), here.Binding.Sha256);
                    Assert.Equal(DecodeBackStatus.Decoded, elsewhere.Status);
                    Assert.Equal(1, elsewhere.DecodedFrames);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(publishedOther), elsewhere.Binding.Sha256);

                    DecodeBackOutcome again = encoder.DecodeBack(ScratchTarget(roots, "exec-a", ownScratch), 3,
                        Cut(time, 120), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Decoded, again.Status);
                    Assert.Equal(3, again.DecodedFrames);
                    Assert.Equal(ownProduced, File.ReadAllBytes(ownScratch));

                    Assert.Equal(EncoderRetirementStatus.Retired,
                        encoder.Retire(Cut(time, 120), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep a live session while decoding both its file and a previously completed output.
        //◇   Because:    Only the file still held by that session is Busy. Once the session ends, its file becomes
        //◇               readable.
        //◆ Scope:
        //◆   Covers:     Observe actual sample count when the requested count is higher.
        //◆   Excludes:   Completeness against the accepted job, which the accepting protocol decides.
        [Fact]
        public void DecodeBack_LiveSessionFileIsBusyAndExpectedCountIsNotTrusted()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    var jpeg = new FramingRulesSubstitute();
                    ReaskingEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification video = EncodeJobsTestData.ProductVideo();
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();

                    const string FirstName = "frames/frame-000000000001.jpg";
                    const string SecondName = "frames/frame-000000000002.jpg";
                    byte[] firstBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", FirstName), 64, 48,
                        Color.FromArgb(0x28, 0x88, 0xC8), Color.FromArgb(0xC8, 0x48, 0x28));
                    byte[] secondBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", SecondName), 64, 48,
                        Color.FromArgb(0x38, 0xA8, 0x48), Color.FromArgb(0x88, 0x28, 0xB8));
                    WindowFact window = EncodeJobsTestData.Window("w1", "exec-a", 0L, 7500000L,
                        EncodeJobsTestData.Frame(2500000L, FirstName, firstBytes.Length,
                            OwnedEncoderRootsSetup.Digest(firstBytes)),
                        EncodeJobsTestData.HeldFrame(5000000L, SecondName, secondBytes.Length,
                            OwnedEncoderRootsSetup.Digest(secondBytes)));
                    ImmutableArray<TimelineInterval> represented =
                        EncodeTimeline.Represented(ImmutableArray.Create(window));
                    Assert.Equal(3, represented.Length);

                    string finished = roots.ScratchLocator("attempt-finished.mp4");
                    byte[] finishedBytes = Produced(encoder, time, EncodeJobsTestData.Job(roots.SourceRoot,
                        "exec-a", "act-1", "job-1", "attempt-1", finished, video, capture, window));
                    Assert.Equal(represented.Length,
                        roots.OwnedDecoder().Decode(finished, represented.Length + 2).Frames.Count);

                    string live = roots.ScratchLocator("attempt-live.mp4");
                    Assert.Equal(EncodeStatus.Started, encoder.Begin(
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-2", "attempt-2",
                            live, video, capture, window),
                        Cut(time, 120), CancellationToken.None, out IEncodeSession session).Status);
                    Assert.True(OwnedEncoderRootsSetup.FilePresent(live));

                    DecodeBackOutcome busy = encoder.Raw.DecodeBack(ScratchTarget(roots, "exec-a", live),
                        represented.Length, Cut(time, 120), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Busy, busy.Status);
                    Assert.Null(busy.Binding);
                    Assert.Equal(0, busy.DecodedFrames);
                    Assert.True(busy.Samples.IsDefault);
                    Assert.Equal(0L, busy.TimescaleHz);
                    Assert.Null(busy.NativeCall);
                    Assert.False(busy.NativeHResult.HasValue);

                    DecodeBackOutcome other = encoder.DecodeBack(ScratchTarget(roots, "exec-a", finished),
                        represented.Length, Cut(time, 120), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Decoded, other.Status);
                    Assert.Equal(represented.Length, other.DecodedFrames);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(finishedBytes), other.Binding.Sha256);

                    Assert.True(session.EncodeFor(TimeSpan.FromSeconds(90), Cut(time, 120),
                        CancellationToken.None).AllFramesWritten);
                    Assert.Equal(EncodeStatus.Finalized,
                        session.Finalize(Cut(time, 120), CancellationToken.None).Status);
                    byte[] liveBytes = File.ReadAllBytes(live);
                    Assert.Equal(represented.Length,
                        roots.OwnedDecoder().Decode(live, represented.Length + 2).Frames.Count);

                    DecodeBackOutcome released = encoder.DecodeBack(ScratchTarget(roots, "exec-a", live),
                        represented.Length, Cut(time, 120), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Decoded, released.Status);
                    Assert.Equal(represented.Length, released.DecodedFrames);
                    Assert.Equal((long)liveBytes.Length, released.Binding.Length);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(liveBytes), released.Binding.Sha256);

                    DecodeBackOutcome asked = encoder.DecodeBack(ScratchTarget(roots, "exec-a", live), 7,
                        Cut(time, 120), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Decoded, asked.Status);
                    Assert.Equal(represented.Length, asked.DecodedFrames);
                    Assert.Equal(represented.Length, asked.Samples.Length);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(liveBytes), asked.Binding.Sha256);
                    Assert.Equal(liveBytes, File.ReadAllBytes(live));

                    Assert.Equal(EncoderRetirementStatus.Retired,
                        encoder.Retire(Cut(time, 120), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Retry the exact same session and a second execution with the same job and attempt ids.
        //◇   Because:    The retry must receive the same session object. The distinct execution only progresses after
        //◇               the first session actually ends.
        [Fact]
        public void Begin_ExactRetryResumesWhileAnotherAttemptWaitsUntilActualRelease()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    var jpeg = new FramingRulesSubstitute();
                    ReaskingEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification video = EncodeJobsTestData.ProductVideo();
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();

                    const string FrameName = "frames/frame-000000000001.jpg";
                    byte[] heldBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", FrameName), 64, 48,
                        Color.FromArgb(0x20, 0x70, 0xC0), Color.FromArgb(0xC0, 0x50, 0x20));
                    byte[] otherBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-b", FrameName), 64, 48,
                        Color.FromArgb(0x40, 0xB0, 0x30), Color.FromArgb(0x90, 0x20, 0xA0));
                    WindowFact heldWindow = EncodeJobsTestData.Window("w1", "exec-a", 0L, 2500000L,
                        EncodeJobsTestData.Frame(0L, FrameName, heldBytes.Length,
                            OwnedEncoderRootsSetup.Digest(heldBytes)));
                    WindowFact otherWindow = EncodeJobsTestData.Window("w1", "exec-b", 0L, 2500000L,
                        EncodeJobsTestData.Frame(0L, FrameName, otherBytes.Length,
                            OwnedEncoderRootsSetup.Digest(otherBytes)));
                    ImmutableArray<TimelineInterval> otherLine =
                        EncodeTimeline.Represented(ImmutableArray.Create(otherWindow));
                    Assert.Equal(1, EncodeTimeline.Represented(ImmutableArray.Create(heldWindow)).Length);
                    Assert.Equal(1, otherLine.Length);

                    string heldScratch = roots.ScratchLocator("attempt-held.mp4");
                    string otherScratch = roots.ScratchLocator("attempt-other.mp4");
                    EncodeJob held = EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1",
                        "attempt-1", heldScratch, video, capture, heldWindow);
                    EncodeJob other = EncodeJobsTestData.Job(roots.SourceRoot, "exec-b", "act-1", "job-1",
                        "attempt-1", otherScratch, video, capture, otherWindow);

                    IEncodeSession first;
                    EncodeOutcome opened = encoder.Begin(held, Cut(time, 120), CancellationToken.None, out first);
                    Assert.Equal(EncodeStatus.Started, opened.Status);
                    Assert.NotNull(first);
                    Assert.Equal(heldScratch, opened.ScratchLocator);
                    Assert.True(OwnedEncoderRootsSetup.FilePresent(heldScratch));

                    IEncodeSession retried;
                    EncodeOutcome again = encoder.Begin(held, Cut(time, 120), CancellationToken.None, out retried);
                    Assert.Equal(EncodeStatus.Started, again.Status);
                    Assert.Same(first, retried);
                    Assert.Equal(heldScratch, again.ScratchLocator);
                    Assert.Null(again.Failure);
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(otherScratch));

                    IEncodeSession refusedSession;
                    EncodeOutcome busy = encoder.Raw.Begin(other, Cut(time, 120), CancellationToken.None,
                        out refusedSession);
                    Assert.Equal(EncodeStatus.Busy, busy.Status);
                    Assert.Null(refusedSession);
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(otherScratch));
                    Assert.Empty(jpeg.Calls());

                    EncodeOutcome ended = retried.Abandon(Cut(time, 120), CancellationToken.None);
                    Assert.Equal(EncodeStatus.Abandoned, ended.Status);
                    Assert.True(OwnedEncoderRootsSetup.FilePresent(heldScratch));

                    IEncodeSession second;
                    EncodeOutcome otherOpened = encoder.Begin(other, Cut(time, 120), CancellationToken.None, out second);
                    Assert.Equal(EncodeStatus.Started, otherOpened.Status);
                    Assert.NotNull(second);
                    Assert.NotSame(first, second);
                    Assert.Equal(otherScratch, otherOpened.ScratchLocator);

                    EncodeSlice written = second.EncodeFor(TimeSpan.FromSeconds(90), Cut(time, 120), CancellationToken.None);
                    Assert.Equal(EncodeStatus.Started, written.Status);
                    Assert.True(written.AllFramesWritten);
                    Assert.Equal(EncodeStatus.Finalized, second.Finalize(Cut(time, 120), CancellationToken.None).Status);

                    FramingRulesSubstitute.Submitted[] submitted = jpeg.Calls();
                    Assert.Equal(1, submitted.Length);
                    Assert.Equal(otherBytes.Length, submitted[0].Length);
                    DecodedNv12 decoded = roots.OwnedDecoder().Decode(otherScratch, otherLine.Length + 2);
                    Assert.Equal(otherLine.Length, decoded.Frames.Count);

                    Assert.Equal(EncoderRetirementStatus.Retired, encoder.Retire(Cut(time, 120), CancellationToken.None).Status);
                    Assert.Equal(EncodeStatus.Busy, encoder.Raw.Begin(other, Cut(time, 120), CancellationToken.None,
                        out IEncodeSession afterRetirement).Status);
                    Assert.Null(afterRetirement);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold the real frame open through the caller's cut and positively observe entry with the
        //◇               oplock.
        //◇   Because:    The first call remains acting and its late answer belongs to the same operation, which must
        //◇               deliver before fresh work runs.
        [Fact]
        public void LateReply_AfterCallerCutRetainsItsOriginalActingSession()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                FileOpenOplock hold = null;
                try
                {
                    var clock = new ManualClock();
                    var jpeg = new FramingRulesSubstitute();
                    ReaskingEncoder encoder = roots.OwnedEncoder(clock, jpeg);
                    string framePath;
                    EncodeJob job = HeldFrameJob(roots, "job-1", "attempt-1", out framePath);
                    Assert.Equal(EncodeStatus.Started,
                        encoder.Begin(job, Cut(clock, 30), CancellationToken.None, out IEncodeSession session).Status);
                    Assert.Equal(EncodeStatus.Started,
                        encoder.Raw.Begin(job, Cut(clock, 30), CancellationToken.None, out IEncodeSession raw).Status);

                    hold = FileOpenOplock.Open(framePath);
                    EncodeSlice unfinished = HeldSliceAtFileEntry(roots, clock, raw, Cut(clock, 30), hold,
                        "the held slice's caller", null);

                    Assert.Equal(EncodeStatus.Unfinished, unfinished.Status);
                    Assert.Equal(0, unfinished.FramesWritten);
                    Assert.False(unfinished.AllFramesWritten);
                    Assert.Empty(jpeg.Calls());

                    IEncodeSession retried;
                    EncodeOutcome again = encoder.Begin(job, Cut(clock, 30), CancellationToken.None, out retried);
                    Assert.Equal(EncodeStatus.Started, again.Status);
                    Assert.Same(session, retried);

                    hold.Close();
                    EncodeSlice acked = RawSliceAnswer(() => raw.EncodeFor(TimeSpan.FromSeconds(120),
                        Cut(clock, 30), CancellationToken.None));
                    Assert.Equal(EncodeStatus.Started, acked.Status);
                    Assert.Equal(0, acked.FramesWritten);
                    Assert.False(acked.AllFramesWritten);
                    Assert.Empty(jpeg.Calls());

                    EncodeSlice progressed = session.EncodeFor(TimeSpan.FromSeconds(120), Cut(clock, 30),
                        CancellationToken.None);
                    Assert.Equal(EncodeStatus.Started, progressed.Status);
                    Assert.Equal(1, progressed.FramesWritten);
                    Assert.True(progressed.AllFramesWritten);
                    Assert.Equal(1, jpeg.Calls().Length);
                    Assert.Equal(EncodeStatus.Finalized,
                        session.Finalize(Cut(clock, 30), CancellationToken.None).Status);
                    Assert.Equal(1, roots.OwnedDecoder().Decode(job.ScratchLocator, 3).Frames.Count);

                    Assert.Equal(EncoderRetirementStatus.Retired,
                        encoder.Retire(Cut(clock, 30), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                //◆ Duty:
                //◆   Actor:      The case.
                //◆   Do:         Release the real hold on every exit before asking native retirement to join.
                if (hold != null) hold.Close();
                roots.Settle(primary);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Ask the encoder itself, not the re-asking caller, on its own thread while a real frame open
        //◇               is held, under a manual cut that never lapses.
        //◇   Because:    Only a call that waits on nothing can come back while its body is still held. Mutation: a
        //◇               wait for the body keeps the caller in the call until the hold ends, so it does not return.
        [Fact]
        public void RawSlice_ReturnsWhileItsHeldBodyActs_AndTheNextAskCollectsThatBodyOnTheSameSession()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                FileOpenOplock hold = null;
                try
                {
                    var clock = new ManualClock();
                    var jpeg = new FramingRulesSubstitute();
                    ReaskingEncoder encoder = roots.OwnedEncoder(clock, jpeg);
                    string framePath;
                    EncodeJob job = HeldFrameJob(roots, "job-1", "attempt-1", out framePath);
                    Assert.Equal(EncodeStatus.Started,
                        encoder.Begin(job, Cut(clock, 30), CancellationToken.None, out IEncodeSession _).Status);
                    Assert.Equal(EncodeStatus.Started,
                        encoder.Raw.Begin(job, Cut(clock, 30), CancellationToken.None, out IEncodeSession raw).Status);

                    hold = FileOpenOplock.Open(framePath);
                    var answered = new EncodeSlice[1];
                    var caller = new Thread(() =>
                    {
                        answered[0] = raw.EncodeFor(TimeSpan.FromSeconds(120), Cut(clock, 30), CancellationToken.None);
                    });
                    caller.IsBackground = true;
                    caller.Start();
                    roots.OwnedThread(caller, "the raw slice's caller");
                    Assert.True(hold.WaitBreak(TimeSpan.FromSeconds(30)),
                        "this owner's own frame read never reached the held file");
                    Assert.True(caller.Join(TimeSpan.FromSeconds(10)),
                        "the caller stayed in the encoder while its submitted body was held");
                    Assert.Equal(EncodeStatus.Unfinished, answered[0].Status);
                    Assert.Equal(0, answered[0].FramesWritten);
                    //◆ BoundInference:
                    //◆   From:       Unfinished, not Busy, for the exact same step asked again while its body acts.
                    //◆   Warrants:   The ask neither waits nor submits a second body beside the acting one.
                    Assert.Equal(EncodeStatus.Unfinished,
                        raw.EncodeFor(TimeSpan.FromSeconds(120), Cut(clock, 30), CancellationToken.None).Status);
                    Assert.Empty(jpeg.Calls());

                    hold.Close();
                    EncodeSlice collected = RawSliceAnswer(() => raw.EncodeFor(TimeSpan.FromSeconds(120),
                        Cut(clock, 30), CancellationToken.None));
                    Assert.Equal(EncodeStatus.Started, collected.Status);
                    Assert.Equal(1, collected.FramesWritten);
                    Assert.True(collected.AllFramesWritten);
                    Assert.Equal(1, jpeg.Calls().Length);
                    Assert.Equal(EncodeStatus.Finalized,
                        encoder.Begin(job, Cut(clock, 30), CancellationToken.None, out IEncodeSession same)
                            .Status == EncodeStatus.Started
                            ? same.Finalize(Cut(clock, 30), CancellationToken.None).Status
                            : EncodeStatus.Failed);
                    Assert.Equal(1, roots.OwnedDecoder().Decode(job.ScratchLocator, 3).Frames.Count);
                    Assert.Equal(EncoderRetirementStatus.Retired,
                        encoder.Retire(Cut(clock, 30), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                if (hold != null) hold.Close();
                roots.Settle(primary);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use one ordinary generated JPEG, decoded by the real provider before any job reaches it,
        //◇               and bind each job's own CaptureTerms to its exact byte count.
        //◇   Because:    The generic byte-bound law is each job's own frozen MaxJpegBytes, not an unrelated testdata
        //◇               default. Proving the one specimen decodable up front keeps the gate's refusal attributable
        //◇               to the byte bound rather than to an unprovable fixture image.
        [Fact]
        public void CaptureBounds_ExactLimitEncodesAndOneOverIsRefusedBeforeImageDecode()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    var jpeg = new FramingRulesSubstitute();
                    ReaskingEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification video = EncodeJobsTestData.ProductVideo();
                    CaptureTerms product = EncodeJobsTestData.ProductCapture();
                    Assert.Equal(196608L, product.MaxJpegBytes);

                    const string FrameName = "frames/frame-000000000001.jpg";
                    byte[] frameBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", FrameName), 64, 48,
                        Color.FromArgb(0x26, 0x86, 0xC6), Color.FromArgb(0xC6, 0x46, 0x26));
                    using (var decodeCheck = new MemoryStream(frameBytes, 0, frameBytes.Length, false, false))
                    using (Image decoded = Image.FromStream(decodeCheck, false, false))
                        Assert.True(decoded.Width > 0 && decoded.Height > 0,
                            "the owned frame failed to decode through the real provider before any job used it");
                    int length = frameBytes.Length;
                    string digest = OwnedEncoderRootsSetup.Digest(frameBytes);
                    CaptureTerms atLimit = EncodeJobsTestData.ProductCaptureWithMaxJpegBytes(length);
                    CaptureTerms oneUnder = EncodeJobsTestData.ProductCaptureWithMaxJpegBytes(length - 1);

                    WindowFact window = EncodeJobsTestData.Window("w1", "exec-a", 0L, 2500000L,
                        EncodeJobsTestData.Frame(0L, FrameName, length, digest));
                    ImmutableArray<TimelineInterval> represented =
                        EncodeTimeline.Represented(ImmutableArray.Create(window));
                    Assert.Equal(1, represented.Length);

                    string acceptedScratch = roots.ScratchLocator("attempt-1.mp4");
                    Assert.Equal(EncodeStatus.Started, encoder.Begin(
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1", "attempt-1",
                            acceptedScratch, video, atLimit, window),
                        Cut(time, 120), CancellationToken.None, out IEncodeSession session).Status);
                    EncodeSlice written = session.EncodeFor(TimeSpan.FromSeconds(90), Cut(time, 120),
                        CancellationToken.None);
                    Assert.Equal(EncodeStatus.Started, written.Status);
                    Assert.Equal(represented.Length, written.FramesWritten);
                    Assert.True(written.AllFramesWritten);
                    Assert.Equal(EncodeStatus.Finalized,
                        session.Finalize(Cut(time, 120), CancellationToken.None).Status);
                    FramingRulesSubstitute.Submitted[] admitted = jpeg.Calls();
                    Assert.Equal(1, admitted.Length);
                    Assert.Equal(length, admitted[0].Length);
                    Assert.Equal(atLimit.MaxJpegBytes, admitted[0].MaxBytes);
                    Assert.Equal(atLimit.FrameWidth, admitted[0].MaxWidth);
                    Assert.Equal(atLimit.FrameHeight, admitted[0].MaxHeight);
                    Assert.Equal(represented.Length,
                        roots.OwnedDecoder().Decode(acceptedScratch, represented.Length + 2).Frames.Count);

                    string refusedScratch = roots.ScratchLocator("attempt-2.mp4");
                    Assert.Equal(EncodeStatus.Started, encoder.Begin(
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-2", "attempt-2",
                            refusedScratch, video, oneUnder, window),
                        Cut(time, 120), CancellationToken.None, out IEncodeSession refusedSession).Status);
                    Assert.True(OwnedEncoderRootsSetup.FilePresent(refusedScratch));
                    EncodeSlice stopped = refusedSession.EncodeFor(TimeSpan.FromSeconds(90), Cut(time, 120),
                        CancellationToken.None);
                    Assert.Equal(EncodeStatus.Failed, stopped.Status);
                    Assert.Equal(0, stopped.FramesWritten);
                    Assert.False(stopped.AllFramesWritten);

                    Assert.Equal(1, jpeg.Calls().Length);
                    Assert.Equal(frameBytes, File.ReadAllBytes(roots.InExecution("exec-a", FrameName)));

                    EncodeOutcome ended = refusedSession.Finalize(Cut(time, 120), CancellationToken.None);
                    Assert.Equal(EncodeStatus.Failed, ended.Status);
                    Assert.Equal("the selected frame's content binding is not an accepted bounded capture payload",
                        ended.Failure);
                    Assert.Null(ended.NativeCall);
                    Assert.False(ended.NativeHResult.HasValue);

                    Assert.Equal(EncoderRetirementStatus.Retired,
                        encoder.Retire(Cut(time, 120), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use actual foreign bytes with their correct accepted digest and length and separately use
        //◇               escaping scratch forms.
        //◇   Because:    A body that followed the foreign path would otherwise encode successfully. The refusal must
        //◇               come from authority, with the foreign sentinel and both scratch candidates untouched.
        [Fact]
        public void Begin_ForeignFrameOrEscapingLocatorIsRefusedBeforeAnyFileOrDecode()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    var jpeg = new FramingRulesSubstitute();
                    ReaskingEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification video = EncodeJobsTestData.ProductVideo();
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();

                    const string FrameName = "frames/frame-000000000001.jpg";
                    byte[] ownBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", FrameName), 64, 48,
                        Color.FromArgb(0x22, 0x82, 0xC2), Color.FromArgb(0xC2, 0x42, 0x22));
                    string foreignFile = roots.InExecution("exec-b", FrameName);
                    byte[] foreignBytes = roots.WriteOwnedJpeg(foreignFile, 64, 48,
                        Color.FromArgb(0x44, 0xB4, 0x34), Color.FromArgb(0x94, 0x24, 0xA4));
                    string ownDigest = OwnedEncoderRootsSetup.Digest(ownBytes);
                    string foreignDigest = OwnedEncoderRootsSetup.Digest(foreignBytes);
                    WindowFact ownWindow = EncodeJobsTestData.Window("w1", "exec-a", 0L, 2500000L,
                        EncodeJobsTestData.Frame(0L, FrameName, ownBytes.Length, ownDigest));
                    Assert.Equal(1, EncodeTimeline.Represented(ImmutableArray.Create(ownWindow)).Length);

                    string scratch = roots.ScratchLocator("attempt-1.mp4");
                    string escapingScratch = Path.Combine(roots.Scratch, "..", "escaped-attempt.mp4");
                    string sourceRootScratch = Path.Combine(roots.Source, "escaped-attempt.mp4");

                    EncodeJob[] refusedJobs =
                    {
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1", "attempt-1",
                            scratch, video, capture, EncodeJobsTestData.Window("w1", "exec-a", 0L, 2500000L,
                                EncodeJobsTestData.Frame(0L, "../exec-b/frames/frame-000000000001.jpg",
                                    foreignBytes.Length, foreignDigest))),
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1", "attempt-1",
                            scratch, video, capture, EncodeJobsTestData.Window("w1", "exec-a", 0L, 2500000L,
                                EncodeJobsTestData.Frame(0L, foreignFile, foreignBytes.Length, foreignDigest))),
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1", "attempt-1",
                            scratch, video, capture, EncodeJobsTestData.Window("w1", "exec-a", 0L, 2500000L,
                                EncodeJobsTestData.Frame(0L, FrameName + ":alt", ownBytes.Length, ownDigest))),
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1", "attempt-1",
                            scratch, video, capture, EncodeJobsTestData.Window("w1", "exec-b", 0L, 2500000L,
                                EncodeJobsTestData.Frame(0L, FrameName, ownBytes.Length, ownDigest))),
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a/../exec-b", "act-1", "job-1",
                            "attempt-1", scratch, video, capture,
                            EncodeJobsTestData.Window("w1", "exec-a/../exec-b", 0L, 2500000L,
                                EncodeJobsTestData.Frame(0L, FrameName, ownBytes.Length, ownDigest))),
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1", "attempt-1",
                            escapingScratch, video, capture, ownWindow),
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1", "attempt-1",
                            sourceRootScratch, video, capture, ownWindow)
                    };
                    foreach (EncodeJob refusedJob in refusedJobs)
                    {
                        EncodeOutcome answer = encoder.Begin(refusedJob, Cut(time, 120), CancellationToken.None,
                            out IEncodeSession none);
                        Assert.True(answer.Status == EncodeStatus.Failed,
                            "expected the declared pre-native refusal for scratch " + refusedJob.ScratchLocator
                            + " and frame " + refusedJob.Windows[0].Frames[0].RelativePath + ", observed "
                            + answer.Status + "; Failure=" + (answer.Failure ?? "(none)"));
                        Assert.Null(none);
                        Assert.NotNull(answer.Failure);
                        Assert.Null(answer.NativeCall);
                        Assert.False(answer.NativeHResult.HasValue);
                    }

                    Assert.Empty(jpeg.Calls());
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(scratch));
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(Path.GetFullPath(escapingScratch)));
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(sourceRootScratch));
                    Assert.Equal(foreignBytes, File.ReadAllBytes(foreignFile));

                    EncodeOutcome opened = encoder.Begin(EncodeJobsTestData.Job(roots.SourceRoot, "exec-a",
                        "act-1", "job-1", "attempt-1", scratch, video, capture, ownWindow),
                        Cut(time, 120), CancellationToken.None, out IEncodeSession session);
                    Assert.Equal(EncodeStatus.Started, opened.Status);
                    Assert.NotNull(session);
                    Assert.True(session.EncodeFor(TimeSpan.FromSeconds(90), Cut(time, 120),
                        CancellationToken.None).AllFramesWritten);
                    Assert.Equal(EncodeStatus.Finalized,
                        session.Finalize(Cut(time, 120), CancellationToken.None).Status);
                    FramingRulesSubstitute.Submitted[] submitted = jpeg.Calls();
                    Assert.Equal(1, submitted.Length);
                    Assert.Equal(ownBytes.Length, submitted[0].Length);
                    Assert.Equal(1, roots.OwnedDecoder().Decode(scratch, 3).Frames.Count);
                    Assert.Equal(foreignBytes, File.ReadAllBytes(foreignFile));

                    Assert.Equal(EncoderRetirementStatus.Retired,
                        encoder.Retire(Cut(time, 120), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◆ Scope:        Distinguish contradictory accepted byte binding from real sharing deferral and later success
        //◆               on the exact retained session.
        [Fact]
        public void EncodeFor_BadSourceBytesFailButUnavailableStorageOnlyDefersTheSlice()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    var jpeg = new FramingRulesSubstitute();
                    ReaskingEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification video = EncodeJobsTestData.ProductVideo();
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();

                    const string FrameName = "frames/frame-000000000001.jpg";
                    const string OtherName = "frames/frame-000000000002.jpg";
                    string framePath = roots.InExecution("exec-a", FrameName);
                    byte[] frameBytes = roots.WriteOwnedJpeg(framePath, 64, 48,
                        Color.FromArgb(0x2A, 0x8A, 0xCA), Color.FromArgb(0xCA, 0x4A, 0x2A));
                    byte[] otherBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", OtherName), 64, 48,
                        Color.FromArgb(0x3A, 0xAA, 0x4A), Color.FromArgb(0x8A, 0x2A, 0xBA));
                    string frameDigest = OwnedEncoderRootsSetup.Digest(frameBytes);
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Bind the shorter declared length to the actual prefix digest.
                    //◇   Because:    The extra byte alone then establishes that length mismatch.
                    var prefix = new byte[frameBytes.Length - 1];
                    Array.Copy(frameBytes, prefix, prefix.Length);

                    FrameReference[] badFrames =
                    {
                        EncodeJobsTestData.Frame(0L, FrameName, frameBytes.Length,
                            OwnedEncoderRootsSetup.Digest(otherBytes)),
                        EncodeJobsTestData.Frame(0L, FrameName, frameBytes.Length + 1, frameDigest),
                        EncodeJobsTestData.Frame(0L, FrameName, prefix.Length,
                            OwnedEncoderRootsSetup.Digest(prefix))
                    };
                    string[] causes =
                    {
                        "the frame file's own bytes are not its accepted content binding",
                        "the frame file ends before its accepted bound length",
                        "the frame file holds more bytes than its accepted binding"
                    };
                    for (int i = 0; i < badFrames.Length; i++)
                    {
                        string scratch = roots.ScratchLocator("attempt-bad-" + i + ".mp4");
                        WindowFact window = EncodeJobsTestData.Window("w1", "exec-a", 0L, 2500000L, badFrames[i]);
                        Assert.Equal(1, EncodeTimeline.Represented(ImmutableArray.Create(window)).Length);
                        IEncodeSession bad;
                        Assert.Equal(EncodeStatus.Started, encoder.Begin(
                            EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-bad-" + i,
                                "attempt-1", scratch, video, capture, window),
                            Cut(time, 120), CancellationToken.None, out bad).Status);
                        EncodeSlice failed = bad.EncodeFor(TimeSpan.FromSeconds(90), Cut(time, 120),
                            CancellationToken.None);
                        Assert.True(failed.Status == EncodeStatus.Failed, "expected Failed for '" + causes[i]
                            + "', observed " + failed.Status + " with " + failed.FramesWritten + " written");
                        Assert.Equal(0, failed.FramesWritten);
                        Assert.False(failed.AllFramesWritten);
                        EncodeOutcome ended = bad.Finalize(Cut(time, 120), CancellationToken.None);
                        Assert.Equal(EncodeStatus.Failed, ended.Status);
                        Assert.Equal(causes[i], ended.Failure);
                        Assert.Null(ended.NativeCall);
                        Assert.False(ended.NativeHResult.HasValue);
                    }

                    Assert.Empty(jpeg.Calls());
                    Assert.Equal(frameBytes, File.ReadAllBytes(framePath));

                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Hold the accepted source file with a real reader-denying handle.
                    //◇   Because:    The otherwise valid frame isolates transient storage refusal, and the same session
                    //◇               later completes once the holder releases.
                    WindowFact exact = EncodeJobsTestData.Window("w1", "exec-a", 0L, 2500000L,
                        EncodeJobsTestData.Frame(0L, FrameName, frameBytes.Length, frameDigest));
                    string deferred = roots.ScratchLocator("attempt-deferred.mp4");
                    Assert.Equal(EncodeStatus.Started, encoder.Begin(
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-exact", "attempt-1",
                            deferred, video, capture, exact),
                        Cut(time, 120), CancellationToken.None, out IEncodeSession session).Status);
                    using (File.Open(framePath, FileMode.Open, FileAccess.Read, FileShare.None))
                    {
                        EncodeSlice held = session.EncodeFor(TimeSpan.FromSeconds(90), Cut(time, 120),
                            CancellationToken.None);
                        Assert.True(held.Status == EncodeStatus.Unavailable, "expected Unavailable while the "
                            + "frame file was held against readers, observed " + held.Status);
                        Assert.Equal(0, held.FramesWritten);
                        Assert.False(held.AllFramesWritten);
                        Assert.Empty(jpeg.Calls());

                        EncodeOutcome refused = encoder.Raw.Begin(EncodeJobsTestData.Job(roots.SourceRoot, "exec-a",
                            "act-1", "job-other", "attempt-1", roots.ScratchLocator("attempt-other.mp4"),
                            video, capture, exact), Cut(time, 120), CancellationToken.None, out IEncodeSession none);
                        Assert.Equal(EncodeStatus.Busy, refused.Status);
                        Assert.Null(none);
                        Assert.False(OwnedEncoderRootsSetup.FilePresent(
                            roots.ScratchLocator("attempt-other.mp4")));
                    }

                    EncodeSlice written = session.EncodeFor(TimeSpan.FromSeconds(90), Cut(time, 120),
                        CancellationToken.None);
                    Assert.Equal(EncodeStatus.Started, written.Status);
                    Assert.Equal(1, written.FramesWritten);
                    Assert.True(written.AllFramesWritten);
                    Assert.Equal(EncodeStatus.Finalized,
                        session.Finalize(Cut(time, 120), CancellationToken.None).Status);
                    FramingRulesSubstitute.Submitted[] submitted = jpeg.Calls();
                    Assert.Equal(1, submitted.Length);
                    Assert.Equal(frameBytes.Length, submitted[0].Length);
                    Assert.Equal(1, roots.OwnedDecoder().Decode(deferred, 3).Frames.Count);
                    Assert.Equal(frameBytes, File.ReadAllBytes(framePath));

                    Assert.Equal(EncoderRetirementStatus.Retired,
                        encoder.Retire(Cut(time, 120), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◆ Scope:        Observe opaque image refusal, explicit abandonment and healthy native work by a distinct job
        //◆               on the same owner.
        [Fact]
        public void OpaqueImageDecodeLeavesItsSessionUnresumableUntilActualCleanupAllowsHealthyWork()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    var jpeg = new FramingRulesSubstitute();
                    ReaskingEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification video = EncodeJobsTestData.ProductVideo();
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();

                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Supply exact bytes that pass the length, digest and arranged framing and fail the
                    //◇               real image decoder.
                    //◇   Because:    The failure isolates the provider's refusal. The case asserts Unresumable without
                    //◇               inventing a Media Foundation call or HRESULT.
                    const string OpaqueName = "frames/frame-000000000001.jpg";
                    var opaqueBytes = new byte[64];
                    opaqueBytes[0] = 0xFF;
                    opaqueBytes[1] = 0xD8;
                    opaqueBytes[2] = 0xFF;
                    opaqueBytes[3] = 0xE0;
                    for (int i = 4; i < opaqueBytes.Length; i++) opaqueBytes[i] = 0x7E;
                    string opaqueFile = roots.WriteOwnedFile(roots.InExecution("exec-a", OpaqueName), opaqueBytes);
                    WindowFact opaqueWindow = EncodeJobsTestData.Window("w1", "exec-a", 0L, 2500000L,
                        EncodeJobsTestData.Frame(0L, OpaqueName, opaqueBytes.Length,
                            OwnedEncoderRootsSetup.Digest(opaqueBytes)));
                    Assert.Equal(1, EncodeTimeline.Represented(ImmutableArray.Create(opaqueWindow)).Length);

                    string scratch = roots.ScratchLocator("attempt-opaque.mp4");
                    Assert.Equal(EncodeStatus.Started, encoder.Begin(
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1", "attempt-1",
                            scratch, video, capture, opaqueWindow),
                        Cut(time, 120), CancellationToken.None, out IEncodeSession session).Status);
                    EncodeSlice stopped = session.EncodeFor(TimeSpan.FromSeconds(90), Cut(time, 120),
                        CancellationToken.None);
                    Assert.True(stopped.Status == EncodeStatus.Unresumable, "an opaque image refusal must leave "
                        + "this session unresumable and the attempt uncontradicted, observed " + stopped.Status
                        + " with " + stopped.FramesWritten + " written");
                    Assert.Equal(0, stopped.FramesWritten);
                    Assert.False(stopped.AllFramesWritten);

                    FramingRulesSubstitute.Submitted[] inspected = jpeg.Calls();
                    Assert.Equal(1, inspected.Length);
                    Assert.Equal(opaqueBytes.Length, inspected[0].Length);
                    Assert.Equal(0xFF, inspected[0].First);
                    Assert.Equal(0xD8, inspected[0].Second);

                    EncodeOutcome notFinalized = session.Finalize(Cut(time, 120), CancellationToken.None);
                    Assert.Equal(EncodeStatus.Unresumable, notFinalized.Status);
                    Assert.NotNull(notFinalized.Failure);
                    Assert.Null(notFinalized.NativeCall);
                    Assert.False(notFinalized.NativeHResult.HasValue);

                    string blocked = roots.ScratchLocator("attempt-blocked.mp4");
                    Assert.Equal(EncodeStatus.Busy, encoder.Raw.Begin(
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-2", "attempt-2",
                            blocked, video, capture, opaqueWindow),
                        Cut(time, 120), CancellationToken.None, out IEncodeSession none).Status);
                    Assert.Null(none);
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(blocked));

                    //◆ BoundInference:
                    //◆   From:       The actual Abandon reply from the opaque session.
                    //◆   Warrants:   It ends the session and retains the established cause. Partial scratch is left for
                    //◆               removal, and the opaque input stays unchanged.
                    EncodeOutcome ended = session.Abandon(Cut(time, 120), CancellationToken.None);
                    Assert.Equal(EncodeStatus.Abandoned, ended.Status);
                    Assert.Equal(notFinalized.Failure, ended.Failure);
                    Assert.Null(ended.NativeCall);
                    Assert.True(OwnedEncoderRootsSetup.FilePresent(scratch));
                    Assert.Equal(opaqueBytes, File.ReadAllBytes(opaqueFile));

                    const string HealthyName = "frames/frame-000000000002.jpg";
                    byte[] healthyBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", HealthyName), 64, 48,
                        Color.FromArgb(0x2C, 0x8C, 0xCC), Color.FromArgb(0xCC, 0x4C, 0x2C));
                    WindowFact healthyWindow = EncodeJobsTestData.Window("w2", "exec-a", 0L, 2500000L,
                        EncodeJobsTestData.Frame(0L, HealthyName, healthyBytes.Length,
                            OwnedEncoderRootsSetup.Digest(healthyBytes)));
                    string healthy = roots.ScratchLocator("attempt-healthy.mp4");
                    Produced(encoder, time, EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-3",
                        "attempt-3", healthy, video, capture, healthyWindow));
                    Assert.Equal(1, roots.OwnedDecoder().Decode(healthy, 3).Frames.Count);
                    Assert.Equal(2, jpeg.Calls().Length);

                    Assert.Equal(EncoderRetirementStatus.Retired,
                        encoder.Retire(Cut(time, 120), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◆ Precondition: The case establishes on the produced bytes that top-level boxes tile the whole file and moov
        //◆               is last before truncating.
        //◆ Scope:
        //◆   Covers:     Observe Undecodable and the independently computed binding for each prefix. The full output
        //◆               supplies a healthy control.
        //◆   Excludes:   Universal MPEG-4 layout or qualification of an accepted job.
        [Fact]
        public void DecodeBack_TruncatedMoovIsUndecodableWithItsOwnCompleteBinding()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    var jpeg = new FramingRulesSubstitute();
                    ReaskingEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification video = EncodeJobsTestData.ProductVideo();
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();

                    const string FirstName = "frames/frame-000000000001.jpg";
                    const string SecondName = "frames/frame-000000000002.jpg";
                    byte[] firstBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", FirstName), 64, 48,
                        Color.FromArgb(0x24, 0x84, 0xC4), Color.FromArgb(0xC4, 0x44, 0x24));
                    byte[] secondBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", SecondName), 64, 48,
                        Color.FromArgb(0x34, 0xA4, 0x44), Color.FromArgb(0x84, 0x24, 0xB4));
                    WindowFact window = EncodeJobsTestData.Window("w1", "exec-a", 0L, 7500000L,
                        EncodeJobsTestData.Frame(2500000L, FirstName, firstBytes.Length,
                            OwnedEncoderRootsSetup.Digest(firstBytes)),
                        EncodeJobsTestData.HeldFrame(5000000L, SecondName, secondBytes.Length,
                            OwnedEncoderRootsSetup.Digest(secondBytes)));
                    ImmutableArray<TimelineInterval> represented =
                        EncodeTimeline.Represented(ImmutableArray.Create(window));
                    Assert.Equal(3, represented.Length);

                    string scratch = roots.ScratchLocator("attempt-1.mp4");
                    byte[] produced = Produced(encoder, time, EncodeJobsTestData.Job(roots.SourceRoot, "exec-a",
                        "act-1", "job-1", "attempt-1", scratch, video, capture, window));
                    Assert.Equal(represented.Length,
                        roots.OwnedDecoder().Decode(scratch, represented.Length + 2).Frames.Count);
                    DecodeBackOutcome complete = encoder.DecodeBack(ScratchTarget(roots, "exec-a", scratch),
                        represented.Length, Cut(time, 120), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Decoded, complete.Status);
                    Assert.Equal(represented.Length, complete.DecodedFrames);
                    Assert.Equal((long)produced.Length, complete.Binding.Length);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(produced), complete.Binding.Sha256);
                    Assert.Equal(represented.Length, complete.Samples.Length);

                    string finalBox = FinalTopLevelBoxType(produced);
                    Assert.True(finalBox == "moov", "this case truncates into the final top-level box and "
                        + "needs that box to be 'moov'; observed '"
                        + (finalBox ?? "(top-level boxes do not tile this file)") + "' in " + produced.Length
                        + " produced bytes");

                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Use a one-byte-short prefix and a half-file prefix of the same output.
                    //◇   Because:    They keep the same leading bytes so the missing box body distinguishes the refusal
                    //◇               from unknown format.
                    var oneShort = new byte[produced.Length - 1];
                    Array.Copy(produced, oneShort, oneShort.Length);
                    var halved = new byte[produced.Length / 2];
                    Array.Copy(produced, halved, halved.Length);
                    Assert.True(halved.Length > 16, "the produced output is too short to truncate meaningfully");
                    string[] prefixes =
                    {
                        roots.WriteOwnedFile(roots.ScratchLocator("one-byte-short.mp4"), oneShort),
                        roots.WriteOwnedFile(roots.ScratchLocator("halved.mp4"), halved)
                    };
                    byte[][] prefixBytes = { oneShort, halved };
                    for (int i = 0; i < prefixes.Length; i++)
                    {
                        DecodeBackOutcome answer = encoder.DecodeBack(ScratchTarget(roots, "exec-a", prefixes[i]),
                            represented.Length, Cut(time, 120), CancellationToken.None);
                        Assert.True(answer.Status == DecodeBackStatus.Undecodable,
                            "expected Undecodable for the " + prefixBytes[i].Length + " byte prefix of a "
                            + produced.Length + " byte output, observed " + answer.Status
                            + "; NativeCall=" + (answer.NativeCall ?? "(none)")
                            + "; NativeHResult=" + (answer.NativeHResult.HasValue
                                ? "0x" + answer.NativeHResult.Value.ToString("x8") : "(none)")
                            + "; DecodedFrames=" + answer.DecodedFrames);
                        Assert.Equal(0, answer.DecodedFrames);
                        Assert.True(answer.Samples.IsDefault);
                        Assert.Equal(0L, answer.TimescaleHz);
                        Assert.Null(answer.NativeCall);
                        Assert.False(answer.NativeHResult.HasValue);
                        Assert.Equal((long)prefixBytes[i].Length, answer.Binding.Length);
                        Assert.Equal(OwnedEncoderRootsSetup.Digest(prefixBytes[i]), answer.Binding.Sha256);
                        Assert.NotEqual(complete.Binding.Sha256, answer.Binding.Sha256);
                    }

                    DecodeBackOutcome again = encoder.DecodeBack(ScratchTarget(roots, "exec-a", scratch),
                        represented.Length, Cut(time, 120), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Decoded, again.Status);
                    Assert.Equal(represented.Length, again.DecodedFrames);
                    Assert.Equal(produced, File.ReadAllBytes(scratch));

                    Assert.Equal(EncoderRetirementStatus.Retired,
                        encoder.Retire(Cut(time, 120), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Compare moov bodies of 1048640 and 1048641 bytes at expected count zero, which still bounds
        //◇               one sample.
        //◇   Because:    The first is materialized and contradicted as having no track. The second is Unavailable with
        //◇               the independently hashed binding and no invented failure.
        [Fact]
        public void DecodeBack_OverMetadataBoundIsUnavailableWithActualBindingThenHealthyWorkProgresses()
        {
            const long MetadataFloorBytes = 1024 * 1024;
            const long MetadataPerSample = 64;
            const long CeilingAtZeroExpected = MetadataFloorBytes + MetadataPerSample;
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    var jpeg = new FramingRulesSubstitute();
                    ReaskingEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification video = EncodeJobsTestData.ProductVideo();
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();

                    byte[] overBytes = SingleMoovFile(CeilingAtZeroExpected + 1);
                    byte[] atBytes = SingleMoovFile(CeilingAtZeroExpected);
                    Assert.Equal(MetadataFloorBytes + 73, (long)overBytes.Length);
                    Assert.Equal(MetadataFloorBytes + 72, (long)atBytes.Length);
                    string overFile = roots.WriteOwnedFile(roots.ScratchLocator("over-metadata.mp4"), overBytes);
                    string atFile = roots.WriteOwnedFile(roots.ScratchLocator("at-metadata.mp4"), atBytes);

                    DecodeBackOutcome declined = encoder.DecodeBack(ScratchTarget(roots, "exec-a", overFile), 0,
                        Cut(time, 120), CancellationToken.None);
                    Assert.True(declined.Status == DecodeBackStatus.Unavailable, "a metadata body of "
                        + (overBytes.Length - 8) + " bytes is over the " + CeilingAtZeroExpected
                        + " byte ceiling at an expected count of zero, observed " + declined.Status
                        + "; NativeCall=" + (declined.NativeCall ?? "(none)"));
                    Assert.Equal((long)overBytes.Length, declined.Binding.Length);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(overBytes), declined.Binding.Sha256);
                    Assert.Equal(0, declined.DecodedFrames);
                    Assert.True(declined.Samples.IsDefault);
                    Assert.Equal(0L, declined.TimescaleHz);
                    Assert.Null(declined.NativeCall);
                    Assert.False(declined.NativeHResult.HasValue);

                    DecodeBackOutcome read = encoder.DecodeBack(ScratchTarget(roots, "exec-a", atFile), 0,
                        Cut(time, 120), CancellationToken.None);
                    Assert.True(read.Status == DecodeBackStatus.Undecodable, "a metadata body of exactly "
                        + CeilingAtZeroExpected + " bytes is within the ceiling and must be read, observed "
                        + read.Status + "; NativeCall=" + (read.NativeCall ?? "(none)"));
                    Assert.Equal((long)atBytes.Length, read.Binding.Length);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(atBytes), read.Binding.Sha256);
                    Assert.Equal(0, read.DecodedFrames);

                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Retry the same larger file with two expected samples.
                    //◇   Because:    Its binding stays the same while the larger request ceiling changes the verdict
                    //◇               from Unavailable to positive container contradiction.
                    DecodeBackOutcome wider = encoder.DecodeBack(ScratchTarget(roots, "exec-a", overFile), 2,
                        Cut(time, 120), CancellationToken.None);
                    Assert.True(wider.Status == DecodeBackStatus.Undecodable, "the same file is within the "
                        + "ceiling for two expected samples, observed " + wider.Status);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(overBytes), wider.Binding.Sha256);
                    Assert.Equal(overBytes, File.ReadAllBytes(overFile));
                    Assert.Equal(atBytes, File.ReadAllBytes(atFile));
                    Assert.Empty(jpeg.Calls());

                    const string FrameName = "frames/frame-000000000001.jpg";
                    byte[] frameBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", FrameName), 64, 48,
                        Color.FromArgb(0x2E, 0x8E, 0xCE), Color.FromArgb(0xCE, 0x4E, 0x2E));
                    WindowFact window = EncodeJobsTestData.Window("w1", "exec-a", 0L, 2500000L,
                        EncodeJobsTestData.Frame(0L, FrameName, frameBytes.Length,
                            OwnedEncoderRootsSetup.Digest(frameBytes)));
                    ImmutableArray<TimelineInterval> represented =
                        EncodeTimeline.Represented(ImmutableArray.Create(window));
                    Assert.Equal(1, represented.Length);
                    string scratch = roots.ScratchLocator("attempt-1.mp4");
                    byte[] produced = Produced(encoder, time, EncodeJobsTestData.Job(roots.SourceRoot, "exec-a",
                        "act-1", "job-1", "attempt-1", scratch, video, capture, window));
                    Assert.Equal(represented.Length,
                        roots.OwnedDecoder().Decode(scratch, represented.Length + 2).Frames.Count);
                    DecodeBackOutcome healthy = encoder.DecodeBack(ScratchTarget(roots, "exec-a", scratch),
                        represented.Length, Cut(time, 120), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Decoded, healthy.Status);
                    Assert.Equal(represented.Length, healthy.DecodedFrames);
                    Assert.Equal((long)produced.Length, healthy.Binding.Length);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(produced), healthy.Binding.Sha256);

                    Assert.Equal(EncoderRetirementStatus.Retired,
                        encoder.Retire(Cut(time, 120), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◆ Scope:
        //◆   Covers:     A zero-length mdhd whose own body offset lands exactly at the materialized moov extent.
        //◆   Excludes:   Any other malformed metadata shape.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Build mdia with hdlr before a zero-body mdhd as mdia's own last child, nested so that chain
        //◇               ends exactly at moov's own declared extent.
        //◇   Because:    Only there does the version-byte read have no further byte to read, reaching the guarded
        //◇               case through the real parser with no native or test-only hook.
        [Fact]
        public void DecodeBack_ZeroBodyMdhdAtMaterializedExtentIsUndecodableWithExactBindingThenHealthyWorkProgresses()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    var jpeg = new FramingRulesSubstitute();
                    ReaskingEncoder encoder = roots.OwnedEncoder(time, jpeg);

                    byte[] adverse = ZeroBodyMdhdAtMaterializedExtent();
                    string adverseFile = roots.WriteOwnedFile(roots.ScratchLocator("zero-body-mdhd.mp4"), adverse);

                    DecodeBackOutcome answer = encoder.DecodeBack(ScratchTarget(roots, "exec-a", adverseFile), 1,
                        Cut(time, 120), CancellationToken.None);
                    Assert.True(answer.Status == DecodeBackStatus.Undecodable, "a zero-body mdhd at the "
                        + "materialized extent must be a typed container contradiction, observed " + answer.Status
                        + "; NativeCall=" + (answer.NativeCall ?? "(none)"));
                    Assert.Equal(0, answer.DecodedFrames);
                    Assert.True(answer.Samples.IsDefault);
                    Assert.Equal(0L, answer.TimescaleHz);
                    Assert.Null(answer.NativeCall);
                    Assert.False(answer.NativeHResult.HasValue);
                    Assert.Equal((long)adverse.Length, answer.Binding.Length);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(adverse), answer.Binding.Sha256);
                    Assert.Equal(adverse, File.ReadAllBytes(adverseFile));

                    const string FrameName = "frames/frame-000000000001.jpg";
                    byte[] frameBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", FrameName), 64, 48,
                        Color.FromArgb(0x27, 0x87, 0xC7), Color.FromArgb(0xC7, 0x47, 0x27));
                    WindowFact window = EncodeJobsTestData.Window("w1", "exec-a", 0L, 2500000L,
                        EncodeJobsTestData.Frame(0L, FrameName, frameBytes.Length,
                            OwnedEncoderRootsSetup.Digest(frameBytes)));
                    string healthyScratch = roots.ScratchLocator("attempt-healthy.mp4");
                    byte[] produced = Produced(encoder, time, EncodeJobsTestData.Job(roots.SourceRoot, "exec-a",
                        "act-1", "job-1", "attempt-1", healthyScratch, EncodeJobsTestData.ProductVideo(),
                        EncodeJobsTestData.ProductCapture(), window));
                    DecodeBackOutcome healthy = encoder.DecodeBack(ScratchTarget(roots, "exec-a", healthyScratch),
                        1, Cut(time, 120), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Decoded, healthy.Status);
                    Assert.Equal(1, healthy.DecodedFrames);
                    Assert.Equal((long)produced.Length, healthy.Binding.Length);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(produced), healthy.Binding.Sha256);

                    Assert.Equal(EncoderRetirementStatus.Retired,
                        encoder.Retire(Cut(time, 120), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold a real entered frame read and try another attempt and unrelated verification before exact
        //◇               delivery.
        //◇   Because:    Both remain Busy while the tail or its answer is owed. The original session consumes its reply
        //◇               before other work can proceed.
        [Fact]
        public void HeldNativeCall_OtherAttemptsStayBusyUntilExactSessionCanContinue()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                FileOpenOplock hold = null;
                try
                {
                    var clock = new ManualClock();
                    var jpeg = new FramingRulesSubstitute();
                    ReaskingEncoder encoder = roots.OwnedEncoder(clock, jpeg);
                    string framePath;
                    EncodeJob job = HeldFrameJob(roots, "job-1", "attempt-1", out framePath);
                    EncodeJob foreign = HeldFrameJob(roots, "job-2", "attempt-2", out framePath);
                    var garbageBytes = new byte[16];
                    for (int i = 0; i < garbageBytes.Length; i++) garbageBytes[i] = 0xFF;
                    string garbage = roots.WriteOwnedFile(roots.ScratchLocator("garbage.mp4"), garbageBytes);

                    Assert.Equal(EncodeStatus.Started,
                        encoder.Begin(job, Cut(clock, 30), CancellationToken.None, out IEncodeSession session).Status);
                    Assert.Equal(EncodeStatus.Started,
                        encoder.Raw.Begin(job, Cut(clock, 30), CancellationToken.None, out IEncodeSession raw).Status);
                    hold = FileOpenOplock.Open(framePath);
                    EncodeSlice unfinished = HeldSliceAtFileEntry(roots, clock, raw, Cut(clock, 30), hold,
                        "the held slice's caller", () =>
                        {
                            EncodeOutcome busy = encoder.Raw.Begin(foreign, Cut(clock, 30), CancellationToken.None,
                                out IEncodeSession none);
                            Assert.Equal(EncodeStatus.Busy, busy.Status);
                            Assert.Null(none);
                            Assert.False(OwnedEncoderRootsSetup.FilePresent(foreign.ScratchLocator));
                        });
                    Assert.Equal(EncodeStatus.Unfinished, unfinished.Status);

                    hold.Close();
                    EncodeOutcome stillBusy = encoder.Raw.Begin(foreign, Cut(clock, 30), CancellationToken.None,
                        out IEncodeSession stillNone);
                    Assert.Equal(EncodeStatus.Busy, stillBusy.Status);
                    Assert.Null(stillNone);
                    DecodeBackOutcome reserved = encoder.Raw.DecodeBack(ScratchTarget(roots, "exec-a", garbage), 1,
                        Cut(clock, 30), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Busy, reserved.Status);
                    Assert.Null(reserved.Binding);

                    EncodeSlice acked = RawSliceAnswer(() => raw.EncodeFor(TimeSpan.FromSeconds(120),
                        Cut(clock, 30), CancellationToken.None));
                    Assert.Equal(EncodeStatus.Started, acked.Status);
                    Assert.Equal(0, acked.FramesWritten);
                    DecodeBackOutcome answered = encoder.DecodeBack(ScratchTarget(roots, "exec-a", garbage), 1,
                        Cut(clock, 30), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Undecodable, answered.Status);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(garbageBytes), answered.Binding.Sha256);

                    Assert.True(session.EncodeFor(TimeSpan.FromSeconds(120), Cut(clock, 30),
                        CancellationToken.None).AllFramesWritten);
                    Assert.Equal(EncodeStatus.Finalized,
                        session.Finalize(Cut(clock, 30), CancellationToken.None).Status);
                    Assert.Equal(1, roots.OwnedDecoder().Decode(job.ScratchLocator, 3).Frames.Count);

                    Assert.Equal(EncodeStatus.Started, encoder.Begin(foreign, Cut(clock, 30), CancellationToken.None,
                        out IEncodeSession second).Status);
                    Assert.NotNull(second);
                    Assert.NotSame(session, second);
                    Assert.True(second.EncodeFor(TimeSpan.FromSeconds(120), Cut(clock, 30),
                        CancellationToken.None).AllFramesWritten);
                    Assert.Equal(EncodeStatus.Finalized,
                        second.Finalize(Cut(clock, 30), CancellationToken.None).Status);
                    Assert.Equal(1, roots.OwnedDecoder().Decode(foreign.ScratchLocator, 3).Frames.Count);

                    Assert.Equal(EncoderRetirementStatus.Retired,
                        encoder.Retire(Cut(clock, 30), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                if (hold != null) hold.Close();
                roots.Settle(primary);
            }
        }

        //◆ Scope:        Check native owner retirement on both sides of the actual join, with the acting job still
        //◆               named while owed.
        [Fact]
        public void Retire_ActingCallStaysOwedUntilActualOwnerThreadJoin()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                FileOpenOplock hold = null;
                try
                {
                    var clock = new ManualClock();
                    var jpeg = new FramingRulesSubstitute();
                    ReaskingEncoder encoder = roots.OwnedEncoder(clock, jpeg);
                    string framePath;
                    EncodeJob job = HeldFrameJob(roots, "job-1", "attempt-1", out framePath);
                    EncodeJob foreign = HeldFrameJob(roots, "job-2", "attempt-2", out framePath);
                    Assert.Equal(EncodeStatus.Started,
                        encoder.Begin(job, Cut(clock, 30), CancellationToken.None, out IEncodeSession _).Status);
                    Assert.Equal(EncodeStatus.Started,
                        encoder.Raw.Begin(job, Cut(clock, 30), CancellationToken.None, out IEncodeSession raw).Status);

                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Stamp both original cuts before advancing either.
                    //◇   Because:    The case controls the lapse without racing a caller's start.
                    MonotonicCut retireCut = Cut(clock, 30);
                    var owed = new EncoderRetirement[1];
                    Thread retiring = null;
                    hold = FileOpenOplock.Open(framePath);
                    EncodeSlice unfinished = HeldSliceAtFileEntry(roots, clock, raw, Cut(clock, 30), hold,
                        "the held slice's caller", () =>
                        {
                            retiring = new Thread(() =>
                            {
                                owed[0] = encoder.Retire(retireCut, CancellationToken.None);
                            });
                            retiring.IsBackground = true;
                            retiring.Start();
                            roots.OwnedThread(retiring, "the retirement caller");
                        });
                    Assert.Equal(EncodeStatus.Unfinished, unfinished.Status);
                    Assert.True(retiring.Join(TimeSpan.FromSeconds(30)),
                        "the retirement caller did not answer at its own cut");

                    Assert.Equal(EncoderRetirementStatus.Owed, owed[0].Status);
                    Assert.Same(job, owed[0].Acting);

                    Assert.Equal(EncodeStatus.Busy,
                        encoder.Raw.Begin(foreign, Cut(clock, 30), CancellationToken.None, out IEncodeSession none)
                            .Status);
                    Assert.Null(none);
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(foreign.ScratchLocator));

                    hold.Close();
                    EncoderRetirement retired = encoder.Retire(Cut(clock, 30), CancellationToken.None);
                    Assert.Equal(EncoderRetirementStatus.Retired, retired.Status);
                    Assert.Null(retired.Acting);
                    EncoderRetirement settled = encoder.Retire(Cut(clock, 30), CancellationToken.None);
                    Assert.Equal(EncoderRetirementStatus.Retired, settled.Status);
                    Assert.Null(settled.Acting);

                    Assert.Empty(jpeg.Calls());
                    Assert.True(OwnedEncoderRootsSetup.FilePresent(job.ScratchLocator));

                    ReaskingEncoder next = roots.OwnedEncoder(clock, new FramingRulesSubstitute());
                    Produced(next, clock, foreign);
                    Assert.Equal(1, roots.OwnedDecoder().Decode(foreign.ScratchLocator, 3).Frames.Count);
                    Assert.Equal(EncoderRetirementStatus.Retired,
                        next.Retire(Cut(clock, 30), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                if (hold != null) hold.Close();
                roots.Settle(primary);
            }
        }

        //◆ Scope:        Retire an unused owner, verify later native work is Busy, and exercise caller-side scratch
        //◆               operations independently.
        [Fact]
        public void Retire_UnusedOwnerNeedsNoNativeContextAndRefusesLaterWork()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    var clock = new ManualClock();
                    var jpeg = new FramingRulesSubstitute();
                    ReaskingEncoder encoder = roots.OwnedEncoder(clock, jpeg);

                    EncoderRetirement first = encoder.Retire(Cut(clock), CancellationToken.None);
                    Assert.Equal(EncoderRetirementStatus.Retired, first.Status);
                    Assert.Null(first.Acting);

                    EncoderRetirement again = encoder.Retire(Cut(clock), CancellationToken.None);
                    Assert.Equal(EncoderRetirementStatus.Retired, again.Status);
                    Assert.Null(again.Acting);

                    //◆ BoundInference:
                    //◆   From:       Busy for a correctly scoped name on an already retired owner.
                    //◆   Warrants:   Native admission is closed. Busy distinguishes it from a missing-file open, which
                    //◆               can
                    //◆               also return no binding.
                    string absent = roots.ScratchLocator("never-written.mp4");
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(absent));
                    var target = new VideoDecodeTarget(new ExecutionBinding(roots.SourceRoot, "exec-1", "act-1"),
                        "job-1", "attempt-1", VideoFileLocation.Scratch, absent);
                    DecodeBackOutcome refusedWork = encoder.Raw.DecodeBack(target, 4, Cut(clock),
                        CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Busy, refusedWork.Status);
                    Assert.Null(refusedWork.Binding);
                    Assert.Equal(0, refusedWork.DecodedFrames);
                    Assert.Null(refusedWork.NativeCall);
                    Assert.False(refusedWork.NativeHResult.HasValue);
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(absent));

                    string residue = roots.WriteOwnedFile(roots.ScratchLocator("residue.mp4"), new byte[] { 7, 7, 7 });
                    Assert.Equal(CleanupOutcome.Removed, encoder.RemoveScratch(residue, Cut(clock), CancellationToken.None));
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(residue));
                    Assert.Equal(CleanupOutcome.AlreadyAbsent, encoder.RemoveScratch(residue, Cut(clock), CancellationToken.None));

                    string later = Path.Combine(roots.Scratch, "later-leaf");
                    ReaskingEncoder provider = roots.OwnedEncoder(clock, jpeg, later);
                    Assert.Equal(EncoderRetirementStatus.Retired, provider.Retire(Cut(clock), CancellationToken.None).Status);
                    provider.PrepareScratchRoot(Cut(clock), CancellationToken.None);
                    Assert.True(OwnedEncoderRootsSetup.DirectoryPresent(later));

                    Assert.Empty(jpeg.Calls());
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Arm the clock so the admission read passes but the next read, inside WaitTurn with the
        //◇               gate still held, already sees the cut ended.
        //◇   Because:    This reaches the one window where Close could submit DoFinalize after withdrawal, with
        //◇               real Media Foundation and no sleep or thread timing.
        [Fact]
        public void Finalize_CutEndsBetweenAdmissionAndOwnerDispatch_WithholdsNativeFinalizeAndResumes()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    var clock = new ManualClock();
                    var jpeg = new FramingRulesSubstitute();
                    ReaskingEncoder encoder = roots.OwnedEncoder(clock, jpeg);
                    string framePath;
                    EncodeJob job = HeldFrameJob(roots, "job-1", "attempt-1", out framePath);
                    MonotonicCut cut = Cut(clock, 30);
                    Assert.Equal(EncodeStatus.Started,
                        encoder.Begin(job, cut, CancellationToken.None, out IEncodeSession session).Status);
                    Assert.True(session.EncodeFor(TimeSpan.FromSeconds(120), cut, CancellationToken.None)
                        .AllFramesWritten);
                    Assert.Equal(EncodeStatus.Started,
                        encoder.Raw.Begin(job, cut, CancellationToken.None, out IEncodeSession raw).Status);

                    clock.ArmAfterNextRead(TimeSpan.FromSeconds(31));
                    EncodeOutcome unfinished = raw.Finalize(cut, CancellationToken.None);
                    Assert.Equal(EncodeStatus.Unfinished, unfinished.Status);

                    //◆ BoundInference:
                    //◆   From:       Started with every interval written, observed on a fresh cut right after
                    //◆               Unfinished.
                    //◆   Warrants:   No native finalize began on this elapsed cut and no stale answer
                    //◆               blocks the session.
                    EncodeSlice resumed = session.EncodeFor(TimeSpan.FromSeconds(120), Cut(clock, 30),
                        CancellationToken.None);
                    Assert.True(resumed.Status == EncodeStatus.Started && resumed.AllFramesWritten,
                        "the elapsed finalize must not block a fresh submission, observed " + resumed.Status);

                    Assert.Equal(EncodeStatus.Finalized,
                        session.Finalize(Cut(clock, 30), CancellationToken.None).Status);
                    Assert.Equal(1, roots.OwnedDecoder().Decode(job.ScratchLocator, 3).Frames.Count);
                    Assert.Equal(EncoderRetirementStatus.Retired,
                        encoder.Retire(Cut(clock, 30), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Guard twin of the finalize case, with Abandon's own release left ungated.
        //◇   Because:    The correction must not stop Abandon's release; this fails only if it is placed too
        //◇               broadly.
        [Fact]
        public void Abandon_CutEndsBetweenAdmissionAndOwnerDispatch_StillReleasesAndAnswersAbandoned()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    var clock = new ManualClock();
                    var jpeg = new FramingRulesSubstitute();
                    ReaskingEncoder encoder = roots.OwnedEncoder(clock, jpeg);
                    string framePath;
                    EncodeJob job = HeldFrameJob(roots, "job-1", "attempt-1", out framePath);
                    MonotonicCut cut = Cut(clock, 30);
                    Assert.Equal(EncodeStatus.Started,
                        encoder.Begin(job, cut, CancellationToken.None, out IEncodeSession _).Status);
                    Assert.Equal(EncodeStatus.Started,
                        encoder.Raw.Begin(job, cut, CancellationToken.None, out IEncodeSession raw).Status);

                    clock.ArmAfterNextRead(TimeSpan.FromSeconds(31));
                    EncodeOutcome unfinished = raw.Abandon(cut, CancellationToken.None);
                    Assert.Equal(EncodeStatus.Unfinished, unfinished.Status);

                    //◆ BoundInference:
                    //◆   From:       Busy once the abandoning body has answered, then Abandoned on the exact retry
                    //◆               and Retired.
                    //◆   Warrants:   The owner retained the Abandon answer and its retirement completed.
                    EncodeSlice stillBusy = RawSliceAnswer(() => raw.EncodeFor(TimeSpan.FromSeconds(120),
                        Cut(clock, 30), CancellationToken.None));
                    Assert.Equal(EncodeStatus.Busy, stillBusy.Status);

                    EncodeOutcome abandoned = raw.Abandon(Cut(clock, 30), CancellationToken.None);
                    Assert.Equal(EncodeStatus.Abandoned, abandoned.Status);
                    Assert.Equal(EncoderRetirementStatus.Retired,
                        encoder.Retire(Cut(clock, 30), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep an owned neighboring scratch file and a real foreign sentinel, with traversal spelling
        //◇               for that sentinel.
        //◇   Because:    An out-of-scope removal would touch observable bytes. The live-session refusal and the later
        //◇               exact removal distinguish custody from absent storage.
        [Fact]
        public void Abandon_LeavesOnlyItsPartialScratchAndRemovalCannotTouchAnotherLocator()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    var jpeg = new FramingRulesSubstitute();
                    ReaskingEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification video = EncodeJobsTestData.ProductVideo();
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();

                    const string FrameName = "frames/frame-000000000001.jpg";
                    byte[] frameBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", FrameName), 64, 48,
                        Color.FromArgb(0x1A, 0x8A, 0xCA), Color.FromArgb(0xCA, 0x3A, 0x1A));
                    WindowFact window = EncodeJobsTestData.Window("w1", "exec-a", 0L, 2500000L,
                        EncodeJobsTestData.Frame(0L, FrameName, frameBytes.Length,
                            OwnedEncoderRootsSetup.Digest(frameBytes)));
                    Assert.Equal(1, EncodeTimeline.Represented(ImmutableArray.Create(window)).Length);

                    var neighbourBytes = new byte[] { 1, 2, 3, 4 };
                    string neighbour = roots.WriteOwnedFile(roots.ScratchLocator("neighbour.mp4"), neighbourBytes);
                    var sentinelBytes = new byte[] { 9, 9, 9 };
                    string sentinel = roots.WriteOwnedFile(roots.UncreatedUnderOwned("sentinel"), sentinelBytes);
                    string escaping = Path.Combine(roots.Scratch, "..", Path.GetFileName(sentinel));
                    Assert.Equal(sentinel, Path.GetFullPath(escaping));

                    string scratch = roots.ScratchLocator("attempt-1.mp4");
                    Assert.Equal(EncodeStatus.Started, encoder.Begin(
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1", "attempt-1",
                            scratch, video, capture, window),
                        Cut(time, 120), CancellationToken.None, out IEncodeSession session).Status);
                    Assert.True(OwnedEncoderRootsSetup.FilePresent(scratch));

                    Assert.Equal(CleanupOutcome.Remaining,
                        encoder.RemoveScratch(scratch, Cut(time, 120), CancellationToken.None));
                    Assert.True(OwnedEncoderRootsSetup.FilePresent(scratch));

                    EncodeOutcome ended = session.Abandon(Cut(time, 120), CancellationToken.None);
                    Assert.Equal(EncodeStatus.Abandoned, ended.Status);
                    Assert.Equal(scratch, ended.ScratchLocator);
                    Assert.True(OwnedEncoderRootsSetup.FilePresent(scratch));
                    Assert.Equal(neighbourBytes, File.ReadAllBytes(neighbour));
                    Assert.Equal(sentinelBytes, File.ReadAllBytes(sentinel));

                    string[] outsideRoot = { sentinel, escaping, roots.Scratch, roots.Source, roots.Owned };
                    foreach (string refused in outsideRoot)
                    {
                        CleanupOutcome answer = encoder.RemoveScratch(refused, Cut(time, 120),
                            CancellationToken.None);
                        Assert.True(answer == CleanupOutcome.Remaining,
                            "removal of " + refused + " outside the configured scratch root answered " + answer);
                    }
                    Assert.Equal(sentinelBytes, File.ReadAllBytes(sentinel));
                    Assert.True(OwnedEncoderRootsSetup.DirectoryPresent(roots.Scratch));
                    Assert.True(OwnedEncoderRootsSetup.DirectoryPresent(roots.Source));

                    using (var denyDelete = new FileStream(scratch, FileMode.Open, FileAccess.Read, FileShare.Read))
                    {
                        CleanupOutcome residue = encoder.RemoveScratch(scratch, Cut(time, 120),
                            CancellationToken.None);
                        Assert.True(OwnedEncoderRootsSetup.FilePresent(scratch));
                        Assert.Equal(CleanupOutcome.RemovalUnconfirmed, residue);

                        //◆ BoundInference:
                        //◆   From:       A second distinct job finalizes while removal of the first scratch remains
                        //◆               denied.
                        //◆   Warrants:   The second session can progress independently of the first attempt's
                        //◆               unconfirmed disk removal.
                        string second = roots.ScratchLocator("attempt-2.mp4");
                        Assert.Equal(EncodeStatus.Started, encoder.Begin(
                            EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-2", "attempt-2",
                                second, video, capture, window),
                            Cut(time, 120), CancellationToken.None, out IEncodeSession next).Status);
                        Assert.True(next.EncodeFor(TimeSpan.FromSeconds(90), Cut(time, 120),
                            CancellationToken.None).AllFramesWritten);
                        Assert.Equal(EncodeStatus.Finalized,
                            next.Finalize(Cut(time, 120), CancellationToken.None).Status);
                        Assert.Equal(1, roots.OwnedDecoder().Decode(second, 3).Frames.Count);
                        Assert.Equal(neighbourBytes, File.ReadAllBytes(neighbour));
                        Assert.Equal(sentinelBytes, File.ReadAllBytes(sentinel));
                        Assert.True(OwnedEncoderRootsSetup.FilePresent(scratch));
                    }

                    Assert.Equal(CleanupOutcome.Removed,
                        encoder.RemoveScratch(scratch, Cut(time, 120), CancellationToken.None));
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(scratch));
                    Assert.Equal(CleanupOutcome.AlreadyAbsent,
                        encoder.RemoveScratch(scratch, Cut(time, 120), CancellationToken.None));
                    Assert.True(OwnedEncoderRootsSetup.FilePresent(neighbour));
                    Assert.Equal(neighbourBytes, File.ReadAllBytes(neighbour));

                    Assert.Equal(EncoderRetirementStatus.Retired,
                        encoder.Retire(Cut(time, 120), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◆ Scope:        Observe nonrecursive scratch-root preparation before the original cut and no new I/O after
        //◆               expiry or withdrawal.
        [Fact]
        public void PrepareScratchRoot_CreatesOnlyItsLeafBeforeTheOriginalCut()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    var clock = new ManualClock();
                    var jpeg = new FramingRulesSubstitute();

                    string leaf = roots.UncreatedUnderOwned("leaf");
                    ReaskingEncoder provider = roots.OwnedEncoder(clock, jpeg, leaf);
                    Assert.False(OwnedEncoderRootsSetup.DirectoryPresent(leaf));
                    provider.PrepareScratchRoot(Cut(clock), CancellationToken.None);
                    Assert.True(OwnedEncoderRootsSetup.DirectoryPresent(leaf));

                    string absentParent = roots.UncreatedUnderOwned("absent");
                    string deep = Path.Combine(absentParent, "leaf");
                    ReaskingEncoder nonrecursive = roots.OwnedEncoder(clock, jpeg, deep);
                    nonrecursive.PrepareScratchRoot(Cut(clock), CancellationToken.None);
                    Assert.False(OwnedEncoderRootsSetup.DirectoryPresent(absentParent));
                    Assert.False(OwnedEncoderRootsSetup.DirectoryPresent(deep));
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(deep));

                    string afterCut = roots.UncreatedUnderOwned("expired");
                    ReaskingEncoder expired = roots.OwnedEncoder(clock, jpeg, afterCut);
                    MonotonicCut original = Cut(clock);
                    clock.Advance(TimeSpan.FromSeconds(5));
                    expired.PrepareScratchRoot(original, CancellationToken.None);
                    Assert.False(OwnedEncoderRootsSetup.DirectoryPresent(afterCut));

                    string afterWithdrawal = roots.UncreatedUnderOwned("withdrawn");
                    ReaskingEncoder withdrawn = roots.OwnedEncoder(clock, jpeg, afterWithdrawal);
                    using (var cancelled = new CancellationTokenSource())
                    {
                        cancelled.Cancel();
                        withdrawn.PrepareScratchRoot(Cut(clock), cancelled.Token);
                    }
                    Assert.False(OwnedEncoderRootsSetup.DirectoryPresent(afterWithdrawal));

                    withdrawn.PrepareScratchRoot(Cut(clock), CancellationToken.None);
                    Assert.True(OwnedEncoderRootsSetup.DirectoryPresent(afterWithdrawal));

                    Assert.Empty(jpeg.Calls());
                    Assert.Equal(EncoderRetirementStatus.Retired, provider.Retire(Cut(clock), CancellationToken.None).Status);
                    Assert.Equal(EncoderRetirementStatus.Retired, nonrecursive.Retire(Cut(clock), CancellationToken.None).Status);
                    Assert.Equal(EncoderRetirementStatus.Retired, expired.Retire(Cut(clock), CancellationToken.None).Status);
                    Assert.Equal(EncoderRetirementStatus.Retired, withdrawn.Retire(Cut(clock), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Place a case-owned file at the scratch-root name and clear it from the case before retry.
        //◇   Because:    Preparation must leave the obstacle and existing contents alone; a fresh call can then provide
        //◇               the eligible directory.
        [Fact]
        public void PrepareScratchRoot_PreservesExistingFilesAndCanProvideAnEligibleLeafLater()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    var clock = new ManualClock();
                    var jpeg = new FramingRulesSubstitute();

                    string leaf = roots.UncreatedUnderOwned("obstacle");
                    var obstacle = new byte[] { 1, 2, 3, 4, 5 };
                    roots.WriteOwnedFile(leaf, obstacle);
                    ReaskingEncoder encoder = roots.OwnedEncoder(clock, jpeg, leaf);

                    encoder.PrepareScratchRoot(Cut(clock), CancellationToken.None);

                    Assert.True(OwnedEncoderRootsSetup.FilePresent(leaf));
                    Assert.False(OwnedEncoderRootsSetup.DirectoryPresent(leaf));
                    Assert.Equal(obstacle, File.ReadAllBytes(leaf));

                    string populated = roots.UncreatedUnderOwned("populated");
                    var kept = new byte[] { 9, 8 };
                    string keptFile = roots.WriteOwnedFile(Path.Combine(populated, "kept.bin"), kept);
                    ReaskingEncoder second = roots.OwnedEncoder(clock, jpeg, populated);
                    second.PrepareScratchRoot(Cut(clock), CancellationToken.None);
                    Assert.True(OwnedEncoderRootsSetup.DirectoryPresent(populated));
                    Assert.True(OwnedEncoderRootsSetup.FilePresent(keptFile));
                    Assert.Equal(kept, File.ReadAllBytes(keptFile));

                    File.Delete(leaf);
                    encoder.PrepareScratchRoot(Cut(clock), CancellationToken.None);
                    Assert.True(OwnedEncoderRootsSetup.DirectoryPresent(leaf));

                    Assert.Empty(jpeg.Calls());
                    Assert.Equal(EncoderRetirementStatus.Retired, encoder.Retire(Cut(clock), CancellationToken.None).Status);
                    Assert.Equal(EncoderRetirementStatus.Retired, second.Retire(Cut(clock), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◆ Scope:
        //◆   Covers:     Exercise drive-relative and root-relative shapes with a valid full-path control.
        //◆   Excludes:   Changing the shared process current directory.
        [Fact]
        public void PrepareScratchRoot_RejectsDriveRelativeAndRootRelativeNames()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    var clock = new ManualClock();
                    var jpeg = new FramingRulesSubstitute();
                    string stem = "mega-enc-amb-" + Guid.NewGuid().ToString("N").Substring(0, 12);
                    string drive = Path.GetPathRoot(Environment.SystemDirectory).Substring(0, 2);

                    string[] refusedNames = { drive + stem, "\\" + stem, stem };
                    foreach (string refused in refusedNames)
                    {
                        string ambient = Path.GetFullPath(refused);
                        Assert.False(OwnedEncoderRootsSetup.DirectoryPresent(ambient));
                        Assert.False(OwnedEncoderRootsSetup.FilePresent(ambient));
                        ReaskingEncoder encoder = roots.OwnedEncoder(clock, jpeg, refused);
                        encoder.PrepareScratchRoot(Cut(clock), CancellationToken.None);
                        Assert.False(OwnedEncoderRootsSetup.DirectoryPresent(ambient));
                        Assert.False(OwnedEncoderRootsSetup.FilePresent(ambient));
                        Assert.Equal(EncoderRetirementStatus.Retired, encoder.Retire(Cut(clock), CancellationToken.None).Status);
                    }

                    string absolute = Path.Combine(roots.Owned, stem);
                    ReaskingEncoder admitted = roots.OwnedEncoder(clock, jpeg, absolute);
                    admitted.PrepareScratchRoot(Cut(clock), CancellationToken.None);
                    Assert.True(OwnedEncoderRootsSetup.DirectoryPresent(absolute));

                    Assert.Empty(jpeg.Calls());
                    Assert.Equal(EncoderRetirementStatus.Retired, admitted.Retire(Cut(clock), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     This host's retained sink rows at each declared frame rate.
        //◇   Fact:       Timescales and per-sample output come from those rows. The nondivisor and held-out cases are
        //◇               observations, not a model for every provider or profile.
        [Fact]
        public void Sink_NondivisorAndHeldOutRatesRetainExactSampleTiming()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    var jpeg = new FramingRulesSubstitute();
                    ReaskingEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification product = EncodeJobsTestData.ProductVideo();
                    var nondivisor = new VideoSpecification(product.Width, product.Height, 30,
                        product.TargetBitsPerSecond, product.MaxVideoBytes);
                    var heldOut = new VideoSpecification(product.Width, product.Height, 1,
                        product.TargetBitsPerSecond, product.MaxVideoBytes);

                    ImmutableArray<TimelineInterval> thirtyLine;
                    DecodeBackOutcome thirty = EncodedSeries(roots, encoder, time, nondivisor, "exec-a",
                        "job-fps30", SinkObservationsTestData.Jitter(), out thirtyLine);
                    Assert.Equal(30000L, thirty.TimescaleHz);
                    AssertRecordedDurations(SinkObservationsTestData.Fps30JitterObserved, thirty,
                        "the jitter row at thirty frames a second");

                    ImmutableArray<TimelineInterval> quarterLine;
                    DecodeBackOutcome quarter = EncodedSeries(roots, encoder, time, heldOut, "exec-b",
                        "job-fps1-quarter", SinkObservationsTestData.Quarter, out quarterLine);
                    Assert.Equal(1000L, quarter.TimescaleHz);
                    AssertRecordedDurations(SinkObservationsTestData.Fps1QuarterObserved, quarter,
                        "the quarter-unit row at one frame a second");

                    ImmutableArray<TimelineInterval> flatLine;
                    DecodeBackOutcome flat = EncodedSeries(roots, encoder, time, heldOut, "exec-c",
                        "job-fps1-jitter", SinkObservationsTestData.Jitter(), out flatLine);
                    Assert.Equal(1000L, flat.TimescaleHz);
                    AssertRecordedDurations(SinkObservationsTestData.Fps1JitterObserved, flat,
                        "the jitter row at one frame a second");

                    Assert.NotEqual(thirty.TimescaleHz, flat.TimescaleHz);
                    Assert.NotEqual(SinkObservationsTestData.Fps30JitterObserved[0],
                        SinkObservationsTestData.Fps1JitterObserved[0]);

                    Assert.Equal(EncoderRetirementStatus.Retired,
                        encoder.Retire(Cut(time, 240), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◆ Scope:
        //◆   Covers:     Observe stable read and actual writer refusal on the selected published output.
        //◆   Excludes:   Delete denial, which the separate held-read removal case exercises.
        [Fact]
        public void VerifyExisting_PublishedOutputKeepsOneStableReadThroughHashAndDecode()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                int denied = 0, allowed = 0, unattributed = 0;
                int probing = 0;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    var jpeg = new FramingRulesSubstitute();
                    VideoSpecification video = EncodeJobsTestData.ProductVideo();
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();

                    const string FrameName = "frames/frame-000000000001.jpg";
                    byte[] frameBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", FrameName), 64, 48,
                        Color.FromArgb(0x10, 0x90, 0xD0), Color.FromArgb(0xD0, 0x30, 0x10));
                    FrameReference frame = EncodeJobsTestData.Frame(0L, FrameName, frameBytes.Length,
                        OwnedEncoderRootsSetup.Digest(frameBytes));
                    WindowFact window = EncodeJobsTestData.Window("w1", "exec-a", 0L, 2500000L, frame);
                    ImmutableArray<TimelineInterval> represented =
                        EncodeTimeline.Represented(ImmutableArray.Create(window));
                    Assert.Equal(1, represented.Length);

                    string scratch = roots.ScratchLocator("attempt-1.mp4");
                    ReaskingEncoder producer = roots.OwnedEncoder(time, jpeg);
                    Assert.Equal(EncodeStatus.Started, producer.Begin(
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1", "attempt-1",
                            scratch, video, capture, window),
                        Cut(time, 120), CancellationToken.None, out IEncodeSession session).Status);
                    Assert.True(session.EncodeFor(TimeSpan.FromSeconds(90), Cut(time, 120), CancellationToken.None).AllFramesWritten);
                    Assert.Equal(EncodeStatus.Finalized, session.Finalize(Cut(time, 120), CancellationToken.None).Status);
                    Assert.Equal(EncoderRetirementStatus.Retired, producer.Retire(Cut(time, 120), CancellationToken.None).Status);

                    const string PublishedName = "videos/out.mp4";
                    string published = roots.InExecution("exec-a", PublishedName);
                    Directory.CreateDirectory(Path.GetDirectoryName(published));
                    File.Copy(scratch, published);
                    byte[] publishedBytes = File.ReadAllBytes(published);

                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Verify on a fresh owner that never began an encode.
                    //◇   Because:    Verification has to acquire its own native context and retire that context itself.
                    ReaskingEncoder fresh = roots.OwnedEncoder(time, new FramingRulesSubstitute());

                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Probe writers with FileShare.Read and count only Windows sharing violation 32.
                    //◇   Because:    A probe that refused existing readers would manufacture a denial even if the
                    //◇               subject allowed writers.
                    //◆ Invariant:    Allow at most three attempts within one original cut. Retry only a settled sharing
                    //◆               refusal with no binding or count and the actual managed open cause. Stop and join
                    //◆               each probe, and clear counters before the next.
                    MonotonicCut contended = Cut(time, 240);
                    var target = new VideoDecodeTarget(new ExecutionBinding(roots.SourceRoot, "exec-a", "act-1"),
                        "job-1", "attempt-1", VideoFileLocation.PublishedOutput, PublishedName);
                    DecodeBackOutcome verified = null;
                    int attemptsMade = 0;
                    for (int attempt = 1; attempt <= 3 && verified == null; attempt++)
                    {
                        attemptsMade = attempt;
                        Assert.True(WritableNow(published), "the published file was not writable before attempt "
                            + attempt + ", so a refusal during it could not be attributed to this owner's read");

                        Volatile.Write(ref allowed, 0);
                        Volatile.Write(ref denied, 0);
                        Volatile.Write(ref unattributed, 0);
                        Volatile.Write(ref probing, 1);
                        var competitor = new Thread(() =>
                        {
                            while (Volatile.Read(ref probing) == 1)
                            {
                                try
                                {
                                    using (File.Open(published, FileMode.Open, FileAccess.Write, FileShare.Read)) { }
                                    Interlocked.Increment(ref allowed);
                                }
                                catch (IOException failure)
                                {
                                    if ((failure.HResult & 0xFFFF) == 32) Interlocked.Increment(ref denied);
                                    else Interlocked.Increment(ref unattributed);
                                }
                                catch (Exception) { Interlocked.Increment(ref unattributed); }
                                //◇ JustifyNonobviousChoice:
                                //◇   Choice:     Pace the competing writer opens.
                                //◇   Because:    An unpaced writer can hold the file for most of the attempt and
                                //◇               prevent any read from being admitted.
                                Thread.Sleep(1);
                            }
                        });
                        competitor.IsBackground = true;
                        competitor.Start();
                        roots.OwnedThread(competitor, "published write probe, attempt " + attempt);

                        DecodeBackOutcome answer = fresh.DecodeBack(target, represented.Length, contended, CancellationToken.None);

                        Volatile.Write(ref probing, 0);
                        Assert.True(competitor.Join(TimeSpan.FromSeconds(30)),
                            "the competing writer thread of attempt " + attempt + " did not join, so its "
                            + "attempts cannot be attributed");

                        if (answer.Status == DecodeBackStatus.Decoded) { verified = answer; break; }

                        Assert.True(answer.Status == DecodeBackStatus.Unavailable,
                            "attempt " + attempt + " neither read the file nor was refused by sharing: observed "
                            + answer.Status + "; NativeCall=" + (answer.NativeCall ?? "(none)")
                            + "; NativeHResult=" + (answer.NativeHResult.HasValue
                                ? "0x" + answer.NativeHResult.Value.ToString("x8") : "(none)")
                            + "; Binding=" + (answer.Binding == null ? "(null)" : "present")
                            + "; DecodedFrames=" + answer.DecodedFrames
                            + "; allowed=" + allowed + " denied=" + denied + " unattributed=" + unattributed);
                        Assert.Null(answer.Binding);
                        Assert.Equal(0, answer.DecodedFrames);
                        Assert.Equal("managed file I/O: open the named file for reading", answer.NativeCall);
                        Assert.True(answer.NativeHResult.HasValue && (answer.NativeHResult.Value & 0xFFFF) == 32,
                            "attempt " + attempt + " was refused for something other than sharing, so it is not "
                            + "a contender win: NativeCall=" + answer.NativeCall + "; NativeHResult="
                            + (answer.NativeHResult.HasValue
                                ? "0x" + answer.NativeHResult.Value.ToString("x8") : "(none)"));
                    }

                    Assert.True(WritableNow(published), "the published file was not writable after the hold ended");

                    Assert.True(verified != null, "none of " + attemptsMade + " attempt(s) was admitted to read "
                        + "the published output - every one was refused by sharing before the read began - so "
                        + "this owner's held-read write denial is unestablished rather than disproved");

                    //◆ BoundInference:
                    //◆   From:       The admitted read with its own denied-write counters.
                    //◆   Warrants:   The independently bound published bytes are stable through verification, and a
                    //◆               competing writer was refused by sharing during that same read.
                    Assert.True(verified.Status == DecodeBackStatus.Decoded,
                        "expected Decoded, observed " + verified.Status
                        + "; NativeCall=" + (verified.NativeCall ?? "(none)")
                        + "; NativeHResult=" + (verified.NativeHResult.HasValue
                            ? "0x" + verified.NativeHResult.Value.ToString("x8") : "(none)")
                        + "; Binding=" + (verified.Binding == null ? "(null)" : "present")
                        + "; DecodedFrames=" + verified.DecodedFrames
                        + "; attempt " + attemptsMade + " of at most 3; allowed=" + allowed + " denied=" + denied
                        + " unattributed=" + unattributed);
                    Assert.NotNull(verified.Binding);
                    Assert.Equal((long)publishedBytes.Length, verified.Binding.Length);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(publishedBytes), verified.Binding.Sha256);
                    Assert.Equal(represented.Length, verified.DecodedFrames);
                    Assert.True(OwnedEncoderRootsSetup.FilePresent(published));
                    Assert.Equal(publishedBytes, File.ReadAllBytes(published));

                    Assert.Equal(0, unattributed);
                    Assert.True(denied > 0, "the admitted read was not observed to deny any competing write "
                        + "attempt (" + allowed + " were allowed during it), so the held read's write denial is "
                        + "unestablished rather than disproved");

                    var foreign = new VideoDecodeTarget(new ExecutionBinding(roots.SourceRoot, "exec-b", "act-1"),
                        "job-1", "attempt-1", VideoFileLocation.PublishedOutput, PublishedName);
                    DecodeBackOutcome elsewhere = fresh.DecodeBack(foreign, represented.Length, Cut(time, 120), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Unavailable, elsewhere.Status);
                    Assert.Null(elsewhere.Binding);

                    Assert.Equal(EncoderRetirementStatus.Retired, fresh.Retire(Cut(time, 120), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                Volatile.Write(ref probing, 0);
                roots.Settle(primary);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold a FileAccess.Write, FileShare.Read handle before opening with FileAccess.Read,
        //◇               FileShare.Read.
        //◇   Because:    Windows sharing checks both directions. The new open does not share the existing writer's
        //◇               access, so it is refused until that writer closes.
        [Fact]
        public void WindowsSharing_ExistingWriteHandleStillDeniesAReadOpenWhoseOwnShareIsOnlyRead()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    string path = roots.UncreatedUnderOwned("sharing-probe");
                    roots.WriteOwnedFile(path, new byte[] { 1, 2, 3 });

                    Assert.True(WritableNow(path));

                    using (File.Open(path, FileMode.Open, FileAccess.Write, FileShare.Read))
                    {
                        IOException denied = Assert.Throws<IOException>(() =>
                            File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read).Dispose());
                        Assert.Equal(32, denied.HResult & 0xFFFF);
                    }

                    File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read).Dispose();
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold the real writer across the entire refused production call.
        //◇   Because:    The deterministically refused open must report its own managed sharing cause without a binding
        //◇               or count. A healthy read on the same owner follows release.
        [Fact]
        public void DecodeBack_RefusedWhileAWriterHoldsThePublishedOutputThenHealthyOnTheSameOwner()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    VideoSpecification video = EncodeJobsTestData.ProductVideo();
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();

                    const string FrameName = "frames/frame-000000000001.jpg";
                    byte[] frameBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", FrameName), 64, 48,
                        Color.FromArgb(0x20, 0x80, 0xC0), Color.FromArgb(0xC0, 0x40, 0x20));
                    WindowFact window = EncodeJobsTestData.Window("w1", "exec-a", 0L, 2500000L,
                        EncodeJobsTestData.Frame(0L, FrameName, frameBytes.Length,
                            OwnedEncoderRootsSetup.Digest(frameBytes)));
                    ImmutableArray<TimelineInterval> represented =
                        EncodeTimeline.Represented(ImmutableArray.Create(window));
                    Assert.Equal(1, represented.Length);

                    string scratch = roots.ScratchLocator("attempt-1.mp4");
                    ReaskingEncoder producer = roots.OwnedEncoder(time, new FramingRulesSubstitute());
                    Assert.Equal(EncodeStatus.Started, producer.Begin(
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1", "attempt-1",
                            scratch, video, capture, window),
                        Cut(time, 120), CancellationToken.None, out IEncodeSession session).Status);
                    Assert.True(session.EncodeFor(TimeSpan.FromSeconds(90), Cut(time, 120), CancellationToken.None).AllFramesWritten);
                    Assert.Equal(EncodeStatus.Finalized, session.Finalize(Cut(time, 120), CancellationToken.None).Status);
                    Assert.Equal(EncoderRetirementStatus.Retired, producer.Retire(Cut(time, 120), CancellationToken.None).Status);

                    const string PublishedName = "videos/out.mp4";
                    string published = roots.InExecution("exec-a", PublishedName);
                    Directory.CreateDirectory(Path.GetDirectoryName(published));
                    File.Copy(scratch, published);
                    byte[] publishedBytes = File.ReadAllBytes(published);

                    ReaskingEncoder fresh = roots.OwnedEncoder(time, new FramingRulesSubstitute());
                    var target = new VideoDecodeTarget(new ExecutionBinding(roots.SourceRoot, "exec-a", "act-1"),
                        "job-1", "attempt-1", VideoFileLocation.PublishedOutput, PublishedName);

                    DecodeBackOutcome refused;
                    using (File.Open(published, FileMode.Open, FileAccess.Write, FileShare.Read))
                    {
                        refused = fresh.DecodeBack(target, represented.Length, Cut(time, 120), CancellationToken.None);
                    }

                    Assert.True(refused.Status == DecodeBackStatus.Unavailable,
                        "expected Unavailable while a writer held the file, observed " + refused.Status
                        + "; NativeCall=" + (refused.NativeCall ?? "(none)")
                        + "; NativeHResult=" + (refused.NativeHResult.HasValue
                            ? "0x" + refused.NativeHResult.Value.ToString("x8") : "(none)"));
                    Assert.Null(refused.Binding);
                    Assert.Equal(0, refused.DecodedFrames);
                    Assert.Equal("managed file I/O: open the named file for reading", refused.NativeCall);
                    Assert.True(refused.NativeHResult.HasValue, "the refusal carried no HResult at all, so its "
                        + "cause is unestablished: NativeCall=" + refused.NativeCall);
                    Assert.Equal(32, refused.NativeHResult.Value & 0xFFFF);

                    DecodeBackOutcome healthy = fresh.DecodeBack(target, represented.Length, Cut(time, 120), CancellationToken.None);
                    Assert.True(healthy.Status == DecodeBackStatus.Decoded,
                        "expected Decoded once the writer closed, observed " + healthy.Status
                        + "; NativeCall=" + (healthy.NativeCall ?? "(none)")
                        + "; NativeHResult=" + (healthy.NativeHResult.HasValue
                            ? "0x" + healthy.NativeHResult.Value.ToString("x8") : "(none)"));
                    Assert.NotNull(healthy.Binding);
                    Assert.Equal((long)publishedBytes.Length, healthy.Binding.Length);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(publishedBytes), healthy.Binding.Sha256);
                    Assert.Equal(represented.Length, healthy.DecodedFrames);

                    Assert.Equal(EncoderRetirementStatus.Retired, fresh.Retire(Cut(time, 120), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◆ Scope:        Bind hashing, container parsing and native counting to one held file through actual delete and
        //◆               move contention, then verify a replacement after release.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Probe with operations that hold no handle of their own and require a real sharing refusal.
        //◇   Because:    This distinguishes the product's own read hold from a lock the test took.
        [Fact]
        public void DecodeBack_HeldReadDeniesRemovalAndReplacementThenPermitsThemAfterItsAnswer()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                int deleteDenied = 0, deleteAllowed = 0, moveDenied = 0, moveAllowed = 0, unattributed = 0;
                int unheld = 0, probing = 0;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    VideoSpecification video = EncodeJobsTestData.ProductVideo();
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();

                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Use a three-sample candidate and a one-sample replacement with distinct digests.
                    //◇   Because:    Both native count and content binding would change if replacement landed during
                    //◇               the admitted read.
                    const string FirstName = "frames/frame-000000000001.jpg";
                    const string SecondName = "frames/frame-000000000002.jpg";
                    byte[] firstBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", FirstName), 64, 48,
                        Color.FromArgb(0x21, 0x81, 0xC1), Color.FromArgb(0xC1, 0x41, 0x21));
                    byte[] secondBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", SecondName), 64, 48,
                        Color.FromArgb(0x31, 0xA1, 0x41), Color.FromArgb(0x81, 0x21, 0xB1));
                    WindowFact candidateWindow = EncodeJobsTestData.Window("w1", "exec-a", 0L, 7500000L,
                        EncodeJobsTestData.Frame(2500000L, FirstName, firstBytes.Length,
                            OwnedEncoderRootsSetup.Digest(firstBytes)),
                        EncodeJobsTestData.HeldFrame(5000000L, SecondName, secondBytes.Length,
                            OwnedEncoderRootsSetup.Digest(secondBytes)));
                    WindowFact replacementWindow = EncodeJobsTestData.Window("w2", "exec-a", 0L, 2500000L,
                        EncodeJobsTestData.Frame(0L, SecondName, secondBytes.Length,
                            OwnedEncoderRootsSetup.Digest(secondBytes)));
                    ImmutableArray<TimelineInterval> represented =
                        EncodeTimeline.Represented(ImmutableArray.Create(candidateWindow));
                    Assert.Equal(3, represented.Length);
                    Assert.Equal(1, EncodeTimeline.Represented(ImmutableArray.Create(replacementWindow)).Length);

                    string candidateScratch = roots.ScratchLocator("attempt-candidate.mp4");
                    string replacementScratch = roots.ScratchLocator("attempt-replacement.mp4");
                    ReaskingEncoder producer = roots.OwnedEncoder(time, new FramingRulesSubstitute());
                    byte[] candidateBytes = Produced(producer, time, EncodeJobsTestData.Job(roots.SourceRoot,
                        "exec-a", "act-1", "job-1", "attempt-1", candidateScratch, video, capture,
                        candidateWindow));
                    byte[] replacementBytes = Produced(producer, time, EncodeJobsTestData.Job(roots.SourceRoot,
                        "exec-a", "act-1", "job-2", "attempt-2", replacementScratch, video, capture,
                        replacementWindow));
                    Assert.NotEqual(OwnedEncoderRootsSetup.Digest(candidateBytes),
                        OwnedEncoderRootsSetup.Digest(replacementBytes));
                    Assert.Equal(EncoderRetirementStatus.Retired,
                        producer.Retire(Cut(time, 120), CancellationToken.None).Status);

                    const string PublishedName = "videos/out.mp4";
                    byte[] publishedBytes = Published(roots, "exec-a", PublishedName, candidateScratch);
                    string published = roots.InExecution("exec-a", PublishedName);
                    string movedAway = roots.InExecution("exec-a", "videos/taken-away.mp4");

                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Calibrate removal and move on a sibling file in the same folder.
                    //◇   Because:    A denial during the case cannot be explained by a permanently denied operation.
                    string sibling = roots.InExecution("exec-a", "videos/sibling.mp4");
                    string siblingMoved = roots.InExecution("exec-a", "videos/sibling-moved.mp4");
                    File.Copy(published, sibling);
                    File.Move(sibling, siblingMoved);
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(sibling));
                    File.Delete(siblingMoved);
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(siblingMoved));

                    ReaskingEncoder fresh = roots.OwnedEncoder(time, new FramingRulesSubstitute());
                    VideoDecodeTarget target = PublishedTarget(roots, "exec-a", PublishedName);

                    //◆ Invariant:    One original cut covers at most three attempts. Stop and join the probe and clear
                    //◆               its counters before another attempt. Retry only a settled sharing loss on open or
                    //◆               an observed successful removal or move at the hold boundary.
                    MonotonicCut contended = Cut(time, 240);
                    DecodeBackOutcome verified = null;
                    int attemptsMade = 0;
                    for (int attempt = 1; attempt <= 3 && verified == null; attempt++)
                    {
                        attemptsMade = attempt;
                        if (OwnedEncoderRootsSetup.FilePresent(movedAway)) File.Delete(movedAway);
                        if (!OwnedEncoderRootsSetup.FilePresent(published))
                            File.Copy(candidateScratch, published);
                        Assert.Equal(publishedBytes, File.ReadAllBytes(published));

                        Volatile.Write(ref deleteDenied, 0);
                        Volatile.Write(ref deleteAllowed, 0);
                        Volatile.Write(ref moveDenied, 0);
                        Volatile.Write(ref moveAllowed, 0);
                        Volatile.Write(ref unheld, 0);
                        Volatile.Write(ref unattributed, 0);
                        Volatile.Write(ref probing, 1);
                        var competitor = new Thread(() =>
                        {
                            while (Volatile.Read(ref probing) == 1)
                            {
                                //◇ JustifyNonobviousChoice:
                                //◇   Choice:     Attempt removal or move only after a write-sharing probe witnesses an
                                //◇               active read hold.
                                //◇   Because:    A destructive probe before the hold would remove the test's own
                                //◇               candidate and establish nothing about the encoder.
                                bool held;
                                try
                                {
                                    using (File.Open(published, FileMode.Open, FileAccess.Write, FileShare.Read)) { }
                                    held = false;
                                    Interlocked.Increment(ref unheld);
                                }
                                catch (IOException failure)
                                {
                                    held = (failure.HResult & 0xFFFF) == 32;
                                    if (!held) Interlocked.Increment(ref unattributed);
                                }
                                catch (Exception)
                                {
                                    held = false;
                                    Interlocked.Increment(ref unattributed);
                                }
                                if (held)
                                {
                                    try
                                    {
                                        File.Delete(published);
                                        Interlocked.Increment(ref deleteAllowed);
                                    }
                                    catch (IOException failure)
                                    {
                                        if ((failure.HResult & 0xFFFF) == 32)
                                            Interlocked.Increment(ref deleteDenied);
                                        else Interlocked.Increment(ref unattributed);
                                    }
                                    catch (Exception) { Interlocked.Increment(ref unattributed); }
                                    try
                                    {
                                        File.Move(published, movedAway);
                                        Interlocked.Increment(ref moveAllowed);
                                    }
                                    catch (IOException failure)
                                    {
                                        if ((failure.HResult & 0xFFFF) == 32)
                                            Interlocked.Increment(ref moveDenied);
                                        else Interlocked.Increment(ref unattributed);
                                    }
                                    catch (Exception) { Interlocked.Increment(ref unattributed); }
                                }
                                Thread.Sleep(1);
                            }
                        });
                        competitor.IsBackground = true;
                        competitor.Start();
                        roots.OwnedThread(competitor, "published removal probe, attempt " + attempt);

                        DecodeBackOutcome answer = fresh.DecodeBack(target, represented.Length, contended,
                            CancellationToken.None);

                        Volatile.Write(ref probing, 0);
                        Assert.True(competitor.Join(TimeSpan.FromSeconds(30)), "the removal probe of attempt "
                            + attempt + " did not join, so its attempts cannot be attributed");

                        int lost = Volatile.Read(ref deleteAllowed) + Volatile.Read(ref moveAllowed);
                        if (answer.Status == DecodeBackStatus.Decoded && lost == 0) { verified = answer; break; }

                        bool refusedBySharing = answer.Status == DecodeBackStatus.Unavailable
                            && answer.Binding == null && answer.DecodedFrames == 0
                            && answer.NativeCall == "managed file I/O: open the named file for reading"
                            && answer.NativeHResult.HasValue && (answer.NativeHResult.Value & 0xFFFF) == 32;
                        Assert.True(refusedBySharing || lost > 0, "attempt " + attempt + " neither read the "
                            + "published output nor was refused by sharing nor lost the candidate: observed "
                            + answer.Status + "; NativeCall=" + (answer.NativeCall ?? "(none)")
                            + "; NativeHResult=" + (answer.NativeHResult.HasValue
                                ? "0x" + answer.NativeHResult.Value.ToString("x8") : "(none)")
                            + "; Binding=" + (answer.Binding == null ? "(null)" : "present")
                            + "; DecodedFrames=" + answer.DecodedFrames
                            + "; deleteDenied=" + deleteDenied + " moveDenied=" + moveDenied
                            + " unheld=" + unheld + " unattributed=" + unattributed);
                    }

                    Assert.True(verified != null, "none of " + attemptsMade + " attempt(s) was admitted to "
                        + "read the published output with the candidate intact, so this owner's held-read "
                        + "removal denial is unestablished rather than disproved");

                    Assert.Equal(0, unattributed);
                    Assert.Equal(0, deleteAllowed);
                    Assert.Equal(0, moveAllowed);
                    Assert.True(deleteDenied > 0, "the admitted read denied no removal attempt, so delete "
                        + "denial is unestablished rather than disproved");
                    Assert.True(moveDenied > 0, "the admitted read denied no move attempt, so replacement "
                        + "denial is unestablished rather than disproved");

                    //◆ BoundInference:
                    //◆   From:       The held read followed by actual removal, replacement and another read.
                    //◆   Warrants:   The first answer's independently hashed bytes and count belong to the first
                    //◆               candidate. The later answer reports the replacement's distinct digest and single
                    //◆               sample.
                    Assert.NotNull(verified.Binding);
                    Assert.Equal((long)publishedBytes.Length, verified.Binding.Length);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(publishedBytes), verified.Binding.Sha256);
                    Assert.Equal(represented.Length, verified.DecodedFrames);
                    Assert.Equal(represented.Length, verified.Samples.Length);
                    Assert.Equal(publishedBytes, File.ReadAllBytes(published));

                    File.Move(published, movedAway);
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(published));
                    Assert.Equal(publishedBytes, File.ReadAllBytes(movedAway));

                    File.Copy(replacementScratch, published);
                    DecodeBackOutcome afterwards = fresh.DecodeBack(target, represented.Length, Cut(time, 120),
                        CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Decoded, afterwards.Status);
                    Assert.Equal(1, afterwards.DecodedFrames);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(replacementBytes), afterwards.Binding.Sha256);
                    Assert.NotEqual(verified.Binding.Sha256, afterwards.Binding.Sha256);

                    File.Delete(published);
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(published));

                    Assert.Equal(EncoderRetirementStatus.Retired,
                        fresh.Retire(Cut(time, 120), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                Volatile.Write(ref probing, 0);
                roots.Settle(primary);
            }
        }

        //◆ Scope:
        //◆   Covers:     Real decode admission expiry with and without an already held published-file reader.
        //◆   Excludes:   Expiry during an already acting Media Foundation read.
        [Fact]
        public void VerifyExisting_RetainsTheHeldReader_WhenNativeReadmissionExpires()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    const string frameName = "frames/frame-000000000001.jpg";
                    const string locator = "videos/out.mp4";
                    byte[] frame = roots.WriteOwnedJpeg(roots.InExecution("exec-a", frameName), 64, 48,
                        Color.FromArgb(0x10, 0x90, 0xD0), Color.FromArgb(0xD0, 0x30, 0x10));
                    WindowFact window = EncodeJobsTestData.Window("w1", "exec-a", 0L, 2500000L,
                        EncodeJobsTestData.Frame(0L, frameName, frame.Length, OwnedEncoderRootsSetup.Digest(frame)));
                    EncodeJob job = EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1", "attempt-1",
                        roots.ScratchLocator("attempt-1.mp4"), EncodeJobsTestData.ProductVideo(),
                        EncodeJobsTestData.ProductCapture(), window);
                    TimeProvider system = TimeProvider.System;
                    ReaskingEncoder producer = roots.OwnedEncoder(system, new FramingRulesSubstitute());
                    Produced(producer, system, job);
                    Assert.Equal(EncoderRetirementStatus.Retired, producer.Retire(Cut(system, 120), CancellationToken.None).Status);
                    byte[] publishedBytes = Published(roots, "exec-a", locator, job.ScratchLocator);
                    string path = roots.InExecution("exec-a", locator);

                    var clock = new ManualClock();
                    var port = new ExpiringDecodePort(roots.OwnedEncoder(clock, new FramingRulesSubstitute()).Raw,
                        clock);
                    var slot = new EncodeJobSlot();
                    var subject = new EncodingAttempt(port, null, null, slot, clock);
                    VideoVerificationRequest Request(MonotonicCut cut, string attempt) =>
                        new VideoVerificationRequest(job.Binding, job.Job, job.Windows, job.Specification, job.Capture,
                            attempt, locator, cut, VideoRules.Mp4V2RuleId);

                    port.ExpireNextDecode();
                    Assert.Equal(VideoProcessingStatus.Expired,
                        subject.VerifyExisting(Request(Cut(clock), job.AttemptId), CancellationToken.None).Status);
                    Assert.Equal(DecodeBackStatus.Expired, port.LastStatus);
                    Assert.Null(slot.ReadActive());
                    Assert.False(WriterSharingRefused(path));

                    MonotonicCut firstCut = Cut(clock, 30);
                    VideoProcessingAnswer paused = null;
                    Exception callerFailure = null;
                    using (FileOpenOplock hold = FileOpenOplock.Open(path))
                    {
                        var caller = new Thread(() =>
                        {
                            try { paused = subject.VerifyExisting(Request(firstCut, job.AttemptId), CancellationToken.None); }
                            catch (Exception failure) { callerFailure = failure; }
                        });
                        caller.IsBackground = true;
                        caller.Start();
                        roots.OwnedThread(caller, "published verification caller");
                        try { Assert.True(hold.WaitBreak(TimeSpan.FromSeconds(20)), "native open did not reach the oplock"); }
                        finally { clock.Advance(firstCut.Bound); }
                        Assert.True(caller.Join(TimeSpan.FromSeconds(20)), "verification did not return at its own cut");
                        Assert.Null(callerFailure);
                        Assert.Equal(VideoProcessingStatus.Pending, paused.Status);
                        Assert.Equal(VideoPendingReason.NativeTail, paused.Pending);
                    }
                    Assert.True(SpinWait.SpinUntil(() =>
                    {
                        Thread.Sleep(10);
                        return WriterSharingRefused(path);
                    }, TimeSpan.FromSeconds(20)),
                        "native decoder did not retain a deny-writer reader after the fixture released the oplock");
                    EncodeJob held = slot.ReadActive();
                    Assert.NotNull(held);

                    port.ExpireNextDecode();
                    VideoProcessingAnswer expired = subject.VerifyExisting(Request(Cut(clock), job.AttemptId),
                        CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Expired, port.LastStatus);
                    Assert.Equal(VideoProcessingStatus.Expired, expired.Status);
                    Assert.Null(expired.VerifiedOutput);
                    Assert.True(WriterSharingRefused(path));
                    Assert.Same(held, slot.ReadActive());

                    int calls = port.DecodeCalls;
                    Assert.Equal(VideoProcessingStatus.Busy,
                        subject.VerifyExisting(Request(Cut(clock), "another-attempt"), CancellationToken.None).Status);
                    Assert.Equal(calls, port.DecodeCalls);
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Ask the same attempt again, each on a fresh cut, while it answers Pending.
                    //◇   Because:    The port reaches the encoder itself, which answers at once while the resumed read
                    //◇               still acts. The completed verification is the claim here.
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    VideoProcessingAnswer completed = subject.VerifyExisting(Request(Cut(clock), job.AttemptId),
                        CancellationToken.None);
                    while (completed.Status == VideoProcessingStatus.Pending
                        && watch.Elapsed < TimeSpan.FromSeconds(60))
                    {
                        Thread.Sleep(2);
                        completed = subject.VerifyExisting(Request(Cut(clock), job.AttemptId), CancellationToken.None);
                    }
                    Assert.Equal(VideoProcessingStatus.Verified, completed.Status);
                    Assert.Equal(locator, completed.VerifiedOutput.Locator);
                    Assert.Equal(publishedBytes.LongLength, completed.VerifiedOutput.Content.Length);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(publishedBytes), completed.VerifiedOutput.Content.Sha256);
                    Assert.Null(slot.ReadActive());
                    Assert.False(WriterSharingRefused(path));
                    Assert.Equal(VideoRetirementStatus.Retired, subject.Retire(Cut(clock), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        private static bool WriterSharingRefused(string path)
        {
            try { using (File.Open(path, FileMode.Open, FileAccess.Write, FileShare.Read)) { } }
            catch (IOException failure) when ((failure.HResult & 0xffff) == 32) { return true; }
            return false;
        }

        //◆ Scope:        Observe the elapsed-first pre-native refusal of absent frozen specification or capture terms.
        [Fact]
        public void Begin_MissingFrozenSpecificationIsTheDeclaredRefusalNotANullDereference()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    var clock = new ManualClock();
                    var jpeg = new FramingRulesSubstitute();
                    ReaskingEncoder encoder = roots.OwnedEncoder(clock, jpeg);
                    string scratch = roots.ScratchLocator("attempt-1.mp4");
                    WindowFact window = EncodeJobsTestData.Window("w1", "exec-a", 0, 1000,
                        EncodeJobsTestData.Frame(100, "frames/frame-000000000001.jpg", 10, "ab"));

                    EncodeJob missing = EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1",
                        "attempt-1", scratch, null, EncodeJobsTestData.ProductCapture(), window);
                    IEncodeSession session;
                    EncodeOutcome refused = encoder.Begin(missing, Cut(clock), CancellationToken.None, out session);
                    Assert.Equal(EncodeStatus.Failed, refused.Status);
                    Assert.Null(session);
                    Assert.Equal(scratch, refused.ScratchLocator);
                    Assert.NotNull(refused.Failure);
                    Assert.Null(refused.NativeCall);
                    Assert.False(refused.NativeHResult.HasValue);

                    EncodeJob noCapture = EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1",
                        "attempt-1", scratch, EncodeJobsTestData.ProductVideo(), null, window);
                    EncodeOutcome withoutTerms = encoder.Begin(noCapture, Cut(clock), CancellationToken.None, out session);
                    Assert.Equal(EncodeStatus.Failed, withoutTerms.Status);
                    Assert.Null(session);

                    MonotonicCut original = Cut(clock);
                    clock.Advance(TimeSpan.FromSeconds(5));
                    EncodeOutcome expired = encoder.Raw.Begin(missing, original, CancellationToken.None, out session);
                    Assert.Equal(EncodeStatus.Expired, expired.Status);
                    Assert.Null(session);

                    Assert.Empty(jpeg.Calls());
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(scratch));
                    Assert.Equal(EncoderRetirementStatus.Retired, encoder.Retire(Cut(clock), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Ask for the literal extreme even dimensions whose unchecked 64-bit BGRA product wraps to a
        //◇               negative value, beside neighbours whose product stays positive and above the array bound.
        //◇   Because:    A preflight that multiplies in place refuses the neighbours and admits the wrapping pair, so
        //◇               only that pair separates a proved bound from an arithmetic accident.
        [Fact]
        public void Begin_RefusesAnUnrepresentableFrameBufferBeforeAnyNativeSubmission_ThenOrdinaryDimensionsEncode()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    var jpeg = new FramingRulesSubstitute();
                    ReaskingEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();

                    const string FrameName = "frames/frame-000000000001.jpg";
                    byte[] frameBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", FrameName), 64, 48,
                        Color.FromArgb(0x1A, 0x7A, 0xBA), Color.FromArgb(0xBA, 0x3A, 0x1A));
                    WindowFact window = EncodeJobsTestData.Window("w1", "exec-a", 0L, 2500000L,
                        EncodeJobsTestData.Frame(0L, FrameName, frameBytes.Length,
                            OwnedEncoderRootsSetup.Digest(frameBytes)));
                    Assert.Equal(1, EncodeTimeline.Represented(ImmutableArray.Create(window)).Length);
                    string scratch = roots.ScratchLocator("attempt-1.mp4");

                    VideoSpecification[] unrepresentable =
                    {
                        new VideoSpecification(2, 268435456, 4, 700000, 100663296L),
                        new VideoSpecification(268435456, 2, 4, 700000, 100663296L),
                        new VideoSpecification(2147483646, 2147483646, 4, 700000, 100663296L)
                    };
                    foreach (VideoSpecification over in unrepresentable)
                    {
                        EncodeOutcome refused = encoder.Begin(EncodeJobsTestData.Job(roots.SourceRoot, "exec-a",
                            "act-1", "job-1", "attempt-1", scratch, over, capture, window),
                            Cut(time, 120), CancellationToken.None, out IEncodeSession none);
                        Assert.True(refused.Status == EncodeStatus.Failed, "expected the declared pre-native refusal"
                            + " for " + over.Width + "x" + over.Height + ", observed " + refused.Status
                            + "; Failure=" + (refused.Failure ?? "(none)"));
                        Assert.Null(none);
                        Assert.Equal(scratch, refused.ScratchLocator);
                        Assert.NotNull(refused.Failure);
                        Assert.Null(refused.NativeCall);
                        Assert.False(refused.NativeHResult.HasValue);
                    }
                    Assert.Empty(jpeg.Calls());
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(scratch));

                    EncodeOutcome opened = encoder.Begin(EncodeJobsTestData.Job(roots.SourceRoot, "exec-a",
                        "act-1", "job-1", "attempt-1", scratch, EncodeJobsTestData.ProductVideo(), capture, window),
                        Cut(time, 120), CancellationToken.None, out IEncodeSession session);
                    Assert.Equal(EncodeStatus.Started, opened.Status);
                    Assert.NotNull(session);
                    Assert.True(session.EncodeFor(TimeSpan.FromSeconds(90), Cut(time, 120),
                        CancellationToken.None).AllFramesWritten);
                    Assert.Equal(EncodeStatus.Finalized,
                        session.Finalize(Cut(time, 120), CancellationToken.None).Status);
                    Assert.Equal(1, jpeg.Calls().Length);
                    Assert.Equal(1, roots.OwnedDecoder().Decode(scratch, 3).Frames.Count);

                    Assert.Equal(EncoderRetirementStatus.Retired,
                        encoder.Retire(Cut(time, 120), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◆ Scope:        Compare one relative spelling in two execution folders and refuse absolute, drive-relative,
        //◆               stream and traversal forms. Historical candidate selection belongs to the caller.
        [Fact]
        public void DecodeBack_PublishedLocatorIsExecutionRelativeAndCannotEscapeItsExecution()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider clock = TimeProvider.System;
                    var jpeg = new FramingRulesSubstitute();
                    ReaskingEncoder encoder = roots.OwnedEncoder(clock, jpeg);
                    const string Published = "videos/out.mp4";
                    var bytesA = new byte[16];
                    var bytesB = new byte[24];
                    for (int i = 0; i < bytesA.Length; i++) bytesA[i] = 0xFF;
                    for (int i = 0; i < bytesB.Length; i++) bytesB[i] = 0xFE;
                    string fileA = roots.WriteOwnedFile(roots.InExecution("exec-a", Published), bytesA);
                    string fileB = roots.WriteOwnedFile(roots.InExecution("exec-b", Published), bytesB);

                    DecodeBackOutcome a = encoder.DecodeBack(PublishedTarget(roots, "exec-a", Published), 4,
                        Cut(clock), CancellationToken.None);
                    DecodeBackOutcome b = encoder.DecodeBack(PublishedTarget(roots, "exec-b", Published), 4,
                        Cut(clock), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Undecodable, a.Status);
                    Assert.Equal(DecodeBackStatus.Undecodable, b.Status);
                    Assert.Equal((long)bytesA.Length, a.Binding.Length);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(bytesA), a.Binding.Sha256);
                    Assert.Equal((long)bytesB.Length, b.Binding.Length);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(bytesB), b.Binding.Sha256);
                    Assert.NotEqual(a.Binding.Sha256, b.Binding.Sha256);

                    //◆ BoundInference:
                    //◆   From:       The invalid locator shapes in this case.
                    //◆   Warrants:   Unavailable with no binding or samples establishes refusal. A missing binding
                    //◆               alone
                    //◆               cannot distinguish admission refusal from a failed open.
                    //◆   LeavesOpen: Whether the request reached native submission.
                    string[] refusedLocators =
                    {
                        fileA,
                        Path.GetPathRoot(Environment.SystemDirectory).Substring(0, 2) + Published,
                        "\\" + Published,
                        "../exec-b/videos/out.mp4",
                        "..\\exec-b\\videos\\out.mp4",
                        Published + ":stream"
                    };
                    foreach (string escaping in refusedLocators)
                    {
                        DecodeBackOutcome escapeDenied = encoder.DecodeBack(PublishedTarget(roots, "exec-a", escaping), 4,
                            Cut(clock), CancellationToken.None);
                        Assert.Equal(DecodeBackStatus.Unavailable, escapeDenied.Status);
                        Assert.Null(escapeDenied.Binding);
                        Assert.Equal(0, escapeDenied.DecodedFrames);
                        Assert.Null(escapeDenied.NativeCall);
                    }

                    var asScratch = new VideoDecodeTarget(new ExecutionBinding(roots.SourceRoot, "exec-a", "act-1"),
                        "job-1", "attempt-1", VideoFileLocation.Scratch, Published);
                    DecodeBackOutcome scratchRefused = encoder.DecodeBack(asScratch, 4, Cut(clock), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Unavailable, scratchRefused.Status);
                    Assert.Null(scratchRefused.Binding);

                    Assert.Equal(bytesA, File.ReadAllBytes(fileA));
                    Assert.Equal(bytesB, File.ReadAllBytes(fileB));
                    Assert.Empty(jpeg.Calls());
                    Assert.Equal(EncoderRetirementStatus.Retired, encoder.Retire(Cut(clock), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Try a write open that still permits readers before and after the contended read.
        //◇   Because:    This calibrates that ordinary write access returns outside the subject's hold.
        private static bool WritableNow(string path)
        {
            try
            {
                using (File.Open(path, FileMode.Open, FileAccess.Write, FileShare.Read)) { }
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private static EncodeJob HeldFrameJob(OwnedEncoderRootsSetup roots, string jobId, string attemptId,
            out string framePath)
        {
            const string FrameName = "frames/frame-000000000001.jpg";
            framePath = roots.InExecution("exec-a", FrameName);
            byte[] frameBytes = roots.WriteOwnedJpeg(framePath, 64, 48,
                Color.FromArgb(0x23, 0x83, 0xC3), Color.FromArgb(0xC3, 0x43, 0x23));
            WindowFact window = EncodeJobsTestData.Window("w1", "exec-a", 0L, 2500000L,
                EncodeJobsTestData.Frame(0L, FrameName, frameBytes.Length,
                    OwnedEncoderRootsSetup.Digest(frameBytes)));
            Assert.Equal(1, EncodeTimeline.Represented(ImmutableArray.Create(window)).Length);
            return EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", jobId, attemptId,
                roots.ScratchLocator("attempt-" + jobId + ".mp4"), EncodeJobsTestData.ProductVideo(),
                EncodeJobsTestData.ProductCapture(), window);
        }

        //◆ BoundInference:
        //◆   From:       The neutral oplock's break notification.
        //◆   Warrants:   The product's frame open actually arrived and remains held until the case releases it.
        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Ask the encoder's own session, not the re-asking caller, on the owned caller thread under a
        //◆               manual cut. Show that the ask came back while its body is held, run the concurrent
        //◆               observation while the hold is live, then end that body's cut. Close the hold on every exit.
        private static EncodeSlice HeldSliceAtFileEntry(OwnedEncoderRootsSetup roots, ManualClock clock,
            IEncodeSession raw, MonotonicCut callerCut, FileOpenOplock hold, string what, Action whileActing)
        {
            var answered = new EncodeSlice[1];
            var caller = new Thread(() =>
            {
                answered[0] = raw.EncodeFor(TimeSpan.FromSeconds(120), callerCut, CancellationToken.None);
            });
            caller.IsBackground = true;
            Assert.False(hold.WaitBreak(TimeSpan.Zero), "another opener reached the held file before this caller");
            caller.Start();
            roots.OwnedThread(caller, what);
            Assert.True(hold.WaitBreak(TimeSpan.FromSeconds(30)), "this owner's own frame read never reached the "
                + "held file, so no real file boundary was entered for " + what);
            Assert.True(caller.Join(TimeSpan.FromSeconds(10)), what + " stayed in the encoder while its body was held");
            if (whileActing != null) whileActing();
            clock.Advance(TimeSpan.FromSeconds(31));
            return answered[0];
        }

        //◆ Duty:
        //◆   Actor:      The case, as the encoder's own caller once a released body may still be finishing.
        //◆   Do:         Ask the same raw slice again, each ask on its own fresh cut, while it answers Unfinished, and
        //◆               return the first other answer. A real-time ceiling turns a body that never answers into a
        //◆               failed case rather than a hung run.
        private static EncodeSlice RawSliceAnswer(Func<EncodeSlice> ask)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            EncodeSlice answer = ask();
            while (answer.Status == EncodeStatus.Unfinished)
            {
                if (watch.Elapsed > TimeSpan.FromSeconds(60))
                    throw new TimeoutException("the raw slice answered Unfinished for longer than the case's ceiling");
                Thread.Sleep(2);
                answer = ask();
            }
            return answer;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Encode the supplied durations using one real JPEG and literal receipt bounds.
        //◇   Because:    The sink's timing is independent of picture choice. Establish the exact interval sequence
        //◇               before native work and require the full written count.
        private static DecodeBackOutcome EncodedSeries(OwnedEncoderRootsSetup roots,
            ReaskingEncoder encoder, TimeProvider time, VideoSpecification video, string execution,
            string jobId, long[] durations, out ImmutableArray<TimelineInterval> represented)
        {
            CaptureTerms capture = EncodeJobsTestData.ProductCapture();
            const string FrameName = "frames/frame-000000000001.jpg";
            byte[] frameBytes = roots.WriteOwnedJpeg(roots.InExecution(execution, FrameName), 64, 48,
                Color.FromArgb(0x22, 0x88, 0xCC), Color.FromArgb(0xCC, 0x44, 0x22));
            string digest = OwnedEncoderRootsSetup.Digest(frameBytes);
            var frames = new FrameReference[durations.Length - 1];
            long boundary = 0;
            for (int i = 0; i < frames.Length; i++)
            {
                boundary += durations[i];
                frames[i] = EncodeJobsTestData.Frame(boundary, FrameName, frameBytes.Length, digest);
            }
            WindowFact window = EncodeJobsTestData.Window("w1", execution, 0L,
                boundary + durations[durations.Length - 1], frames);
            represented = EncodeTimeline.Represented(ImmutableArray.Create(window));
            Assert.Equal(durations.Length, represented.Length);
            for (int i = 0; i < durations.Length; i++)
                Assert.True(represented[i].End - represented[i].Start == durations[i], "interval " + i
                    + " of the arranged series is " + (represented[i].End - represented[i].Start)
                    + " hundred-nanosecond units instead of the row's own " + durations[i]);
            double budget = durations.Length + 120;
            string scratch = roots.ScratchLocator(jobId + ".mp4");
            EncodeOutcome opened = encoder.Begin(EncodeJobsTestData.Job(roots.SourceRoot, execution, "act-1",
                jobId, "attempt-1", scratch, video, capture, window), Cut(time, budget),
                CancellationToken.None, out IEncodeSession session);
            Assert.True(opened.Status == EncodeStatus.Started, "the arranged series did not open: "
                + opened.Status + "; Failure=" + (opened.Failure ?? "(none)"));
            EncodeSlice written = session.EncodeFor(TimeSpan.FromSeconds(durations.Length),
                Cut(time, budget), CancellationToken.None);
            Assert.True(written.AllFramesWritten, "the arranged " + durations.Length
                + " interval series wrote only " + written.FramesWritten + " of them, with status "
                + written.Status);
            Assert.Equal(EncodeStatus.Finalized,
                session.Finalize(Cut(time, budget), CancellationToken.None).Status);
            DecodeBackOutcome decoded = encoder.DecodeBack(ScratchTarget(roots, execution, scratch),
                durations.Length, Cut(time, budget), CancellationToken.None);
            Assert.True(decoded.Status == DecodeBackStatus.Decoded, "the produced series did not read back: "
                + decoded.Status + "; DecodedFrames=" + decoded.DecodedFrames
                + "; NativeCall=" + (decoded.NativeCall ?? "(none)"));
            Assert.Equal(durations.Length, decoded.DecodedFrames);
            return decoded;
        }

        //◆ Invariant:    The literal duration row is the oracle. Expected presentation is its running sum from zero.
        private static void AssertRecordedDurations(long[] recorded, DecodeBackOutcome decoded, string what)
        {
            Assert.Equal(recorded.Length, decoded.Samples.Length);
            long presentation = 0;
            for (int i = 0; i < recorded.Length; i++)
            {
                DecodedSample sample = decoded.Samples[i];
                Assert.True(sample.Duration == recorded[i], what + ": sample " + i + " lasted "
                    + sample.Duration + " container units instead of the recorded " + recorded[i]);
                Assert.True(sample.Presentation == presentation, what + ": sample " + i
                    + " is presented at " + sample.Presentation + " instead of " + presentation
                    + ", so the series does not run from zero by exactly the recorded durations");
                presentation += recorded[i];
            }
        }

        //◆ Scope:
        //◆   Covers:     Read enough ordinary and extended top-level headers to establish whole-file tiling and
        //◆               identify the last box.
        //◆   Excludes:   Judging the subject's container verdict.
        private static string FinalTopLevelBoxType(byte[] bytes)
        {
            string last = null;
            long at = 0;
            while (at + 8 <= bytes.Length)
            {
                long size = ((long)bytes[at] << 24) | ((long)bytes[at + 1] << 16)
                    | ((long)bytes[at + 2] << 8) | bytes[at + 3];
                int header = 8;
                if (size == 1)
                {
                    if (at + 16 > bytes.Length) return null;
                    size = 0;
                    for (int i = 8; i < 16; i++) size = (size << 8) | bytes[at + i];
                    header = 16;
                }
                if (size < header || at + size > bytes.Length) return null;
                last = new string(new[] { (char)bytes[at + 4], (char)bytes[at + 5], (char)bytes[at + 6],
                    (char)bytes[at + 7] });
                at += size;
            }
            return at == bytes.Length ? last : null;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Build one top-level moov with exactly the requested zero-filled body length.
        //◇   Because:    It isolates the materialization ceiling and, when read, positively lacks a track.
        private static byte[] SingleMoovFile(long bodyLength)
        {
            var bytes = new byte[8 + bodyLength];
            long size = bytes.Length;
            bytes[0] = (byte)(size >> 24);
            bytes[1] = (byte)(size >> 16);
            bytes[2] = (byte)(size >> 8);
            bytes[3] = (byte)size;
            bytes[4] = (byte)'m';
            bytes[5] = (byte)'o';
            bytes[6] = (byte)'o';
            bytes[7] = (byte)'v';
            return bytes;
        }

        //◆ Scope:
        //◆   Covers:     Build the minimal moov > trak > mdia chain whose last child is a zero-body mdhd, so each
        //◆               container's own declared size ends exactly where mdhd's body offset falls.
        //◆   Excludes:   minf/stbl and any box this case's own parser reads only after the guarded mdhd check.
        private static byte[] ZeroBodyMdhdAtMaterializedExtent()
        {
            var hdlrBody = new byte[12];
            hdlrBody[8] = (byte)'v';
            hdlrBody[9] = (byte)'i';
            hdlrBody[10] = (byte)'d';
            hdlrBody[11] = (byte)'e';
            byte[] hdlr = Boxed("hdlr", hdlrBody);
            byte[] mdhd = Boxed("mdhd", new byte[0]);
            var mdiaBody = new byte[hdlr.Length + mdhd.Length];
            Array.Copy(hdlr, mdiaBody, hdlr.Length);
            Array.Copy(mdhd, 0, mdiaBody, hdlr.Length, mdhd.Length);
            return Boxed("moov", Boxed("trak", Boxed("mdia", mdiaBody)));
        }

        private static byte[] Boxed(string type, byte[] body)
        {
            var bytes = new byte[8 + body.Length];
            long size = bytes.Length;
            bytes[0] = (byte)(size >> 24);
            bytes[1] = (byte)(size >> 16);
            bytes[2] = (byte)(size >> 8);
            bytes[3] = (byte)size;
            bytes[4] = (byte)type[0];
            bytes[5] = (byte)type[1];
            bytes[6] = (byte)type[2];
            bytes[7] = (byte)type[3];
            Array.Copy(body, 0, bytes, 8, body.Length);
            return bytes;
        }

        //◆ Scope:
        //◆   Covers:     Run a healthy accepted job to real finalization and return its bytes for an independent
        //◆               binding.
        //◆   Excludes:   Direct observation of a particular opening, slice or ending, which its case drives itself.
        private static byte[] Produced(ReaskingEncoder encoder, TimeProvider time, EncodeJob job)
        {
            IEncodeSession session;
            EncodeOutcome opened = encoder.Begin(job, Cut(time, 120), CancellationToken.None, out session);
            Assert.True(opened.Status == EncodeStatus.Started, "the arranged production did not open: "
                + opened.Status + "; Failure=" + (opened.Failure ?? "(none)"));
            Assert.True(session.EncodeFor(TimeSpan.FromSeconds(90), Cut(time, 120),
                CancellationToken.None).AllFramesWritten);
            Assert.Equal(EncodeStatus.Finalized, session.Finalize(Cut(time, 120), CancellationToken.None).Status);
            return File.ReadAllBytes(Path.GetFullPath(job.ScratchLocator));
        }

        //◆ Scope:
        //◆   Covers:     Publish the case's produced bytes into its execution folder and read them back.
        //◆   Excludes:   Publication by the encoder.
        private static byte[] Published(OwnedEncoderRootsSetup roots, string executionId, string relativePath,
            string producedFile)
        {
            string published = roots.InExecution(executionId, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(published));
            File.Copy(producedFile, published);
            return File.ReadAllBytes(published);
        }

        private static VideoDecodeTarget ScratchTarget(OwnedEncoderRootsSetup roots, string executionId,
            string locator)
        {
            return new VideoDecodeTarget(new ExecutionBinding(roots.SourceRoot, executionId, "act-1"),
                "job-1", "attempt-1", VideoFileLocation.Scratch, locator);
        }

        private static VideoDecodeTarget PublishedTarget(OwnedEncoderRootsSetup roots, string executionId, string locator)
        {
            return new VideoDecodeTarget(new ExecutionBinding(roots.SourceRoot, executionId, "act-1"),
                "job-1", "attempt-1", VideoFileLocation.PublishedOutput, locator);
        }
    }
}
