//◆ Real encode/decode, file-authority, timing, disclosure and physical owner-retirement cases of this owner.
//◆ Best-known arts: owner-local contract cases; independent observations; real held boundaries.
//◇ Minimal sufficiency: one neutral file-oplock facility and this unit's own arrangements; no new mechanics.
using System;
using System.Collections.Generic;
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
        public void DecodeBack_RefusesAdditionalTrackAndWrongProfile_WhileKeepingValidOutput()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    MediaFoundationEncoder encoder = roots.OwnedEncoder(time, new FramingRulesSubstitute());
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

        //◇ The mutations use only ordinary 32-bit boxes from this test's own small encoded file.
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


        //◆ One operation's own cut, stamped from the very provider the owner was given, at the moment the
        //◆  operation begins, exactly as composition would stamp it. Advancing a manual clock past the bound is how
        //◆  a case ends a cut; no case shortens a bound to simulate an expiry it did not actually reach.
        private static MonotonicCut Cut(TimeProvider time, double seconds = 5)
        {
            return new MonotonicCut(time.GetTimestamp(), TimeSpan.FromSeconds(seconds));
        }

        //◆ Use real Media Foundation; retain observed native-call/HRESULT, never infer a general frame-rate ceiling.
        //◇ A terminal opening releases native custody; removing an already-created scratch file is separate.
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
                    MediaFoundationEncoder encoder = roots.OwnedEncoder(time, jpeg);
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

                    //◇ Only FramesPerSecond leaves the product profile; width, height and bit rate stay the
                    //◇  frozen ones so the rejection is attributable to the one extreme field alone.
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

                    //◇ No frame was ever consulted: the rejection happened before any sample work.
                    Assert.Empty(jpeg.Calls());

                    //◇ A terminal session answer releases the native writer, sample and frame resources and
                    //◇  the live-session slot; it does not delete the scratch file the sink already created
                    //◇  at Path before type configuration. Removing it is IEncoder's own separate, explicit
                    //◇  RemoveScratch, exercised here under a fresh cut rather than assumed.
                    CleanupOutcome removal = encoder.RemoveScratch(rejectedScratch, Cut(time, 120), CancellationToken.None);
                    Assert.True(removal == CleanupOutcome.Removed || removal == CleanupOutcome.AlreadyAbsent,
                        "expected the rejected opening's own file to be removable, observed " + removal);
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(rejectedScratch));

                    //◇ The SAME owner then opens and runs a DIFFERENT, ordinary job to a real finalized output,
                    //◇  which is what establishes that the rejected opening retained no custody and spent no
                    //◇  owner: a second native sink opens healthily on the very thread the rejection ran on.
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

                    //◇ Exactly this healthy job's own frame was read, once, and an INDEPENDENT decoder
                    //◇  establishes that real media came out of the healthy course.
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

        //◆ A case-owned file occupies the scratch leaf; remove that obstacle before the independent healthy request.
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
                    MediaFoundationEncoder encoder = roots.OwnedEncoder(time, jpeg);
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

                    //◇ A case-owned FILE occupies the exact directory the opening must create for its scratch
                    //◇  locator, so the managed directory call fails for a real reason of this filesystem and
                    //◇  not because the locator was out of scope: the locator itself is admissible.
                    string leaf = roots.ScratchLocator("occupied-leaf");
                    var obstacle = new byte[] { 4, 5, 6, 7 };
                    roots.WriteOwnedFile(leaf, obstacle);
                    string scratch = Path.Combine(leaf, "attempt-1.mp4");
                    EncodeJob job = EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1",
                        "attempt-1", scratch, video, capture, window);

                    //◇ The opening is refused as startup uncertainty of this owner's own managed call. It
                    //◇  carries that call's own reason and NO native fact at all: a null call and a null
                    //◇  HRESULT, because no Media Foundation call was the thing that failed.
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

                    //◇ The obstacle is this case's file, not the subject's: it is neither removed nor replaced
                    //◇  by a directory, no scratch file was written beneath it, and no frame was consulted.
                    Assert.True(OwnedEncoderRootsSetup.FilePresent(leaf));
                    Assert.False(OwnedEncoderRootsSetup.DirectoryPresent(leaf));
                    Assert.Equal(obstacle, File.ReadAllBytes(leaf));
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(scratch));
                    Assert.Empty(jpeg.Calls());

                    //◇ The CASE clears the obstacle, so the refusal above is attributable to it alone. The
                    //◇  SAME owner then opens the SAME job and runs it to a real finalized output, which is
                    //◇  what establishes that the refusal retained no custody and spent no owner.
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

                    //◇ Exactly this job's own frame was read, once, and an INDEPENDENT decoder establishes
                    //◇  that real media came out of the healthy course.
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

        //◆ Use retained SinkObservations rows and real encode/decode; equal totals cannot replace per-sample checks.
        //◆ The oracle is the retained literal row, which is this host's own recorded sink output for exactly
        //◆  these submitted durations; no expected value here is computed by the subject or from its model.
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
                    MediaFoundationEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification product = EncodeJobsTestData.ProductVideo();

                    //◇ Nine submitted durations that separate the rounding cases: a quarter second, then
                    //◇  three of 1.5 container units and three of 2.5, each of which a half-up rule and a
                    //◇  truncating one answer differently.
                    ImmutableArray<TimelineInterval> tinyLine;
                    DecodeBackOutcome tiny = EncodedSeries(roots, encoder, time, product, "exec-a", "job-tiny",
                        SinkObservationsTestData.Tiny, out tinyLine);
                    Assert.Equal(4000L, tiny.TimescaleHz);
                    AssertRecordedDurations(SinkObservationsTestData.ProductTinyObserved, tiny,
                        "the tiny-duration row at the product profile");

                    //◇ Equal totals cannot replace the per-sample check: these same nine durations with two
                    //◇  interior ones exchanged have the identical total, and the element-wise comparison
                    //◇  above rejects them at the element that moved.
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

                    //◇ Twelve submitted durations of a quarter unit each between quarter seconds: no single
                    //◇  one of them rounds to anything, so what the row records is where the accumulated
                    //◇  remainder is paid out.
                    ImmutableArray<TimelineInterval> quarterLine;
                    DecodeBackOutcome quarter = EncodedSeries(roots, encoder, time, product, "exec-b",
                        "job-quarter", SinkObservationsTestData.Quarter, out quarterLine);
                    Assert.Equal(4000L, quarter.TimescaleHz);
                    AssertRecordedDurations(SinkObservationsTestData.ProductQuarterObserved, quarter,
                        "the quarter-unit row at the product profile");

                    //◇ Three hundred submitted durations a tenth of a millisecond either side of the product
                    //◇  cadence: the long running-drift series, where a single sample's rounding says nothing
                    //◇  and only the recorded sequence does.
                    ImmutableArray<TimelineInterval> jitterLine;
                    DecodeBackOutcome jitter = EncodedSeries(roots, encoder, time, product, "exec-c",
                        "job-jitter", SinkObservationsTestData.Jitter(), out jitterLine);
                    Assert.Equal(4000L, jitter.TimescaleHz);
                    AssertRecordedDurations(SinkObservationsTestData.ProductJitterObserved, jitter,
                        "the jitter row at the product profile");

                    //◆ The product-profile conversion this unit's own computation declares agrees with each
                    //◆  recorded row on actual output. This is the one place the model and the real sink meet;
                    //◆  the rows remain the oracle, and this observation is checked at the product profile
                    //◆  because that is the profile a published output is qualified at.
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

        //◆ Preserve the ShapedLag/ShapedAhead literal rows and their one-unit rejecting controls.
        //◆ A series' final sample keeps round-half-up of its own submitted length: the interior correction
        //◆  that pays off accumulated drift is not applied to it, and one container unit is the whole
        //◆  difference, so this case states both ends of each recorded row literally.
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
                    MediaFoundationEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification product = EncodeJobsTestData.ProductVideo();

                    //◇ Forty-five submitted durations whose running presentation ends BEHIND the exact one.
                    ImmutableArray<TimelineInterval> lagLine;
                    DecodeBackOutcome lag = EncodedSeries(roots, encoder, time, product, "exec-a", "job-lag",
                        SinkObservationsTestData.ShapedLag, out lagLine);
                    Assert.Equal(4000L, lag.TimescaleHz);
                    AssertRecordedDurations(SinkObservationsTestData.ShapedLagObserved, lag,
                        "the lagging shaped row at the product profile");

                    //◆ Its last submitted interval is 2658604 hundred-nanosecond units, which is 1063.4416
                    //◆  container units at timescale 4000; the recorded answer is the round-half-up 1063 and
                    //◆  NOT the 1064 an interior drift correction would have produced. The one-unit control:
                    //◆  the per-sample comparison above is what refuses that neighbour.
                    int lagLast = SinkObservationsTestData.ShapedLagObserved.Length - 1;
                    Assert.Equal(2658604L, SinkObservationsTestData.ShapedLag[lagLast]);
                    Assert.Equal(1063L, SinkObservationsTestData.ShapedLagObserved[lagLast]);
                    Assert.Equal(1063L, lag.Samples[lagLast].Duration);
                    Assert.NotEqual(1064L, lag.Samples[lagLast].Duration);

                    //◇ Forty-five more whose running presentation ends AHEAD of the exact one, so the
                    //◇  uncorrected final sample is short rather than long.
                    ImmutableArray<TimelineInterval> aheadLine;
                    DecodeBackOutcome ahead = EncodedSeries(roots, encoder, time, product, "exec-b",
                        "job-ahead", SinkObservationsTestData.ShapedAhead, out aheadLine);
                    Assert.Equal(4000L, ahead.TimescaleHz);
                    AssertRecordedDurations(SinkObservationsTestData.ShapedAheadObserved, ahead,
                        "the leading shaped row at the product profile");

                    //◆ Its last submitted interval is 1876386 units, which is 750.5544 container units; the
                    //◆  recorded answer is the round-half-up 751 and NOT the 750 the interior correction would
                    //◆  have produced. Both shaped ends therefore keep plain rounding, in opposite directions.
                    int aheadLast = SinkObservationsTestData.ShapedAheadObserved.Length - 1;
                    Assert.Equal(1876386L, SinkObservationsTestData.ShapedAhead[aheadLast]);
                    Assert.Equal(751L, SinkObservationsTestData.ShapedAheadObserved[aheadLast]);
                    Assert.Equal(751L, ahead.Samples[aheadLast].Duration);
                    Assert.NotEqual(750L, ahead.Samples[aheadLast].Duration);

                    //◆ And the product-profile conversion this unit's own computation declares agrees with
                    //◆  both recorded rows on actual output, final sample included.
                    Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(lagLine, lag));
                    Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(aheadLine, ahead));

                    Assert.Equal(EncoderRetirementStatus.Retired,
                        encoder.Retire(Cut(time, 240), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◆ Use the retained fifteen-sample DisclosureObservations oracle and independent decoded-plane measurements.
        //◆ The expected paint comes only from that retained row's own regions and thresholds; the arrangement is
        //◆  established against the row's flags before anything is encoded, and every measurement is taken from
        //◆  independently decoded planes, never from anything this owner reports about its own output.
        [Fact]
        public void Disclosures_AreVisibleOnIndependentlyDecodedNv12Samples()
        {
            //◆ One container unit of this profile's own timescale, in hundred-nanosecond units: the retained row
            //◆  records sample durations in container units, and this is what the accepted window bounds carry.
            const long Unit = 2500;
            const int Rows = 15;
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    var jpeg = new FramingRulesSubstitute();
                    MediaFoundationEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification product = EncodeJobsTestData.ProductVideo();
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();
                    //◇ The retained row's own frame extent, at the product cadence it was recorded at.
                    var video = new VideoSpecification(DisclosureObservationsTestData.Width,
                        DisclosureObservationsTestData.Height, 4, product.TargetBitsPerSecond,
                        product.MaxVideoBytes);

                    //◇ One real flat bright image serves every shown frame: what this row addresses is the
                    //◇  bands and cards painted around the image, so a uniform image makes each marker's own
                    //◇  region separable from unpainted content without measuring the picture itself.
                    const string FrameName = "frames/frame-000000000001.jpg";
                    byte[] frameBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", FrameName), 64, 48,
                        Color.FromArgb(0xE8, 0xE8, 0xE8), Color.FromArgb(0xD0, 0xD0, 0xD0));
                    string digest = OwnedEncoderRootsSetup.Digest(frameBytes);

                    //◆ The accepted windows that carry the retained row's own conditions: requested spans with
                    //◆  their own images and established missing extents, unrequested separations between them,
                    //◆  two overlaps that change covering membership without any separation, and one pair of
                    //◆  coinciding bounds whose order the facts do not establish.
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
                    //◇ The arrangement is established against the retained row BEFORE anything is encoded, so
                    //◇  a wrong layout fails here by index instead of being measured as if it were the row.
                    //◇  Which disclosure each interval carries is the policy component's own answer, proved in
                    //◇  its own home; what this case owns is that the arrangement states the row's conditions
                    //◇  and that the encoded pixels then show them.
                    long[] durations = DisclosureObservationsTestData.Durations();
                    bool[] between = DisclosureObservationsTestData.Between();
                    bool[] gapCard = DisclosureObservationsTestData.GapCard();
                    bool[] heldRow = DisclosureObservationsTestData.Held();
                    bool[] missing = DisclosureObservationsTestData.Missing();
                    bool[] windowEdge = DisclosureObservationsTestData.WindowBoundary();
                    bool[] unestablished = DisclosureObservationsTestData.UnestablishedBoundary();
                    Assert.Equal(Rows, durations.Length);

                    //◆ The job this encode will actually compose from, built before the represented timeline
                    //◆  and the expected disclosures, so BOTH are derived from the very windows and the very
                    //◆  attempt-level loss array production is given rather than from a parallel copy.
                    string scratch = roots.ScratchLocator("attempt-disclosures.mp4");
                    EncodeJob job = EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1",
                        "attempt-1", scratch, video, capture, accepted);

                    //◆ The frozen job really carries THIS arrangement, established on the values the timeline
                    //◆  and the disclosures actually read: the window count, each window's own identity in
                    //◆  order, both of its receipt bounds, and its own frame occurrences and extent count. A
                    //◆  dropped, reordered or re-bounded window fails here by index.
                    //◇ Nothing here compares the arrays themselves: an ImmutableArray answers equality by its
                    //◇  own backing store, so two snapshots holding the very same windows answer unequal. That
                    //◇  is a property of the snapshot, never a fact about what the job carries.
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
                    //◇ An ordinary encode job states the observed "none of those" for attempt-level loss,
                    //◇  which is what the retained row's own Missing flags were recorded against; the
                    //◇  verification route is the one handed no loss input at all.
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
                        //◇ This row records no image-selection uncertainty, so none may be painted.
                        Assert.False(shown[i].UnestablishedSelection, at + " discloses an image-selection "
                            + "uncertainty the recorded row does not carry");
                    }

                    //◇ One real encode of exactly those fifteen intervals, then its own verification.
                    IEncodeSession session;
                    EncodeOutcome opened = encoder.Begin(job, Cut(time, 240), CancellationToken.None,
                        out session);
                    Assert.True(opened.Status == EncodeStatus.Started, "the disclosure course did not open: "
                        + opened.Status + "; Failure=" + (opened.Failure ?? "(none)"));
                    EncodeSlice written = session.EncodeFor(TimeSpan.FromSeconds(120), Cut(time, 240),
                        CancellationToken.None);
                    Assert.True(written.AllFramesWritten, "the fifteen-interval course wrote only "
                        + written.FramesWritten + " with status " + written.Status);
                    Assert.Equal(EncodeStatus.Finalized,
                        session.Finalize(Cut(time, 240), CancellationToken.None).Status);

                    //◇ Only the nine shown frames read an image at all: a gap or an unrequested card paints
                    //◇  itself and reads nothing.
                    Assert.Equal(9, jpeg.Calls().Length);

                    //◇ The sample timing of this very output, against the same retained row, by the oracle the
                    //◇  sink cases use; then the planes themselves, decoded independently.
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

                    //◆ Each recorded condition is measured in its own retained region, with its own retained
                    //◆  threshold, on the independently decoded planes: the centre says which of the image, the
                    //◆  no-footage card and the unrequested card is shown; the left border edge says whether the
                    //◆  held perimeter is there; the top band row says whether missing time is disclosed; and the
                    //◆  bottom band row separates a window edge from an unestablished one by its own V level.
                    //◆ Every condition is asserted in BOTH directions, so a marker painted where the row records
                    //◆  none fails exactly as one missing where the row records it does.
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

        //◆ root-gap-final-15 ("Encoder: require a present (possibly empty) losses array and retain it with
        //◆  the original EncodeJob"): the frozen EncodeJob.Losses this attempt was actually given is this test's
        //◆  own authored loss, never a window's own Missing extent.
        [Fact]
        public void Disclosures_PaintTheEncodeJobsOwnLossSpan_WhileTheWindowCarriesNoMissingAndHealthyFootageStaysClear()
        {
            //◇ One container unit of this profile's own timescale, as in the disclosure row above.
            const long Unit = 2500;
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    var jpeg = new FramingRulesSubstitute();
                    MediaFoundationEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification product = EncodeJobsTestData.ProductVideo();
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();
                    var video = new VideoSpecification(DisclosureObservationsTestData.Width,
                        DisclosureObservationsTestData.Height, 4, product.TargetBitsPerSecond, product.MaxVideoBytes);

                    const string FrameName = "frames/frame-000000000001.jpg";
                    byte[] frameBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", FrameName), 64, 48,
                        Color.FromArgb(0xE8, 0xE8, 0xE8), Color.FromArgb(0xD0, 0xD0, 0xD0));
                    string digest = OwnedEncoderRootsSetup.Digest(frameBytes);

                    //◆ Real footage end to end, no window.Missing at all: the only authored loss is this
                    //◆  attempt's own frozen EncodeJob.Losses, on the receipt axis, covering exactly the second
                    //◆  interval and none of the first.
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

                    //◇ Both intervals show real footage: no duplicated-overlap read of the one accepted image.
                    Assert.Equal(2, jpeg.Calls().Length);

                    DecodeBackOutcome decoded = encoder.DecodeBack(ScratchTarget(roots, "exec-a", scratch),
                        represented.Length, Cut(time, 120), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Decoded, decoded.Status);

                    DecodedNv12 planes = roots.OwnedDecoder().Decode(scratch, represented.Length + 2);
                    Assert.Equal(represented.Length, planes.Frames.Count);
                    Assert.True(planes.VisibleWidth >= DisclosureObservationsTestData.Width
                        && planes.VisibleHeight >= DisclosureObservationsTestData.Height,
                        "the decoder's visible region cannot contain this row's own frame; " + planes.Observed);

                    double healthyTopV = planes.Chroma(planes.Frames[0], DisclosureObservationsTestData.TopPlane,
                        DisclosureObservationsTestData.TopXFrom, DisclosureObservationsTestData.TopXTo,
                        DisclosureObservationsTestData.TopYFrom, DisclosureObservationsTestData.TopYTo);
                    Assert.True(healthyTopV <= DisclosureObservationsTestData.MissingVAbove,
                        "the first interval carries no authored loss at all and must show no Missing band; "
                        + "top V was " + healthyTopV);

                    double lossTopV = planes.Chroma(planes.Frames[1], DisclosureObservationsTestData.TopPlane,
                        DisclosureObservationsTestData.TopXFrom, DisclosureObservationsTestData.TopXTo,
                        DisclosureObservationsTestData.TopYFrom, DisclosureObservationsTestData.TopYTo);
                    Assert.True(lossTopV > DisclosureObservationsTestData.MissingVAbove,
                        "the second interval lies exactly inside the frozen EncodeJob's own loss extent and must "
                        + "show the Missing band even though window.Missing is empty; top V was " + lossTopV);

                    Assert.Equal(EncoderRetirementStatus.Retired,
                        encoder.Retire(Cut(time, 120), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◆ root-gap-final-15: the composed, independently decoded proof of what the band MEANS, on a loss
        //◆  aligned to no represented boundary. Three real footage intervals and one authored envelope that
        //◆  begins and ends strictly inside the middle one: only that sample warns, its neighbours stay clear,
        //◆  and the warned sample's own image region still decodes as the accepted footage. That is the whole
        //◆  claim - a coverage warning painted over footage that remains visible - and it fails both for a body
        //◆  that spread the band across the timeline and for one that stopped warning at all.
        [Fact]
        public void Disclosures_ANonalignedLossWarnsOnlyTheIntervalsItReaches_WhileItsOwnFootageStillDecodes()
        {
            //◇ One container unit of this profile's own timescale, as in the disclosure row above.
            const long Unit = 2500;
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    var jpeg = new FramingRulesSubstitute();
                    MediaFoundationEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification product = EncodeJobsTestData.ProductVideo();
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();
                    var video = new VideoSpecification(DisclosureObservationsTestData.Width,
                        DisclosureObservationsTestData.Height, 4, product.TargetBitsPerSecond, product.MaxVideoBytes);

                    const string FrameName = "frames/frame-000000000001.jpg";
                    byte[] frameBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", FrameName), 64, 48,
                        Color.FromArgb(0xE8, 0xE8, 0xE8), Color.FromArgb(0xD0, 0xD0, 0xD0));
                    string digest = OwnedEncoderRootsSetup.Digest(frameBytes);

                    //◆ Real accepted footage across all three intervals, no window.Missing anywhere, and one
                    //◆  frozen attempt-level envelope whose own bounds lie strictly between the middle
                    //◆  interval's boundaries, so no represented boundary coincides with either end of it.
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

                    //◇ All three intervals show real footage: none of them is a card.
                    Assert.Equal(3, jpeg.Calls().Length);

                    DecodeBackOutcome decoded = encoder.DecodeBack(ScratchTarget(roots, "exec-a", scratch),
                        represented.Length, Cut(time, 120), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Decoded, decoded.Status);

                    DecodedNv12 planes = roots.OwnedDecoder().Decode(scratch, represented.Length + 2);
                    Assert.Equal(represented.Length, planes.Frames.Count);
                    Assert.True(planes.VisibleWidth >= DisclosureObservationsTestData.Width
                        && planes.VisibleHeight >= DisclosureObservationsTestData.Height,
                        "the decoder's visible region cannot contain this row's own frame; " + planes.Observed);

                    //◆ Every sample measured in the same retained regions and thresholds the fifteen-sample row
                    //◆  uses, in BOTH directions: the band exactly where the envelope reaches and nowhere else,
                    //◆  and footage rather than a card at the centre of all three - the warned sample included.
                    //◇ The centre reading separates footage from the no-footage and unrequested cards by their
                    //◇  own recorded brightness levels. It does not establish that the decoded picture is the
                    //◇  source image; identity of the held bytes is the source-binding cases' own claim.
                    for (int i = 0; i < represented.Length; i++)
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

        //◆ The real producer shape (Calculates_FailureWindows.Component.Computation___FailureWindows.cs
        //◆  `Derived`; Collects_BrowserFramesAndResourceSamples BuffersAndProtects_TemporaryFrames
        //◆  Component.Protocol___FrameBuffer.cs's lead-in extent): window.From is a derived bound
        //◆  (SourceKnown=false, SourceTick literally 0), and the lead-in MissingExtent reuses that exact bound
        //◆  as its own From and the first selected frame's own Represented point (SourceKnown=true) as its To.
        //◇ Traced in FailureWindows/FrameSelection, not the producer join C is separately authoring; this
        //◇  unit holds no reference to that box, only an independent reconstruction of its documented shape.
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

        //◆ root-gap-final-15: the real producer's lead-in shape is a SUPPORTED accepted job, so this owner owes
        //◆  it the same completion every other supported shape gets - every represented interval written, a
        //◆  finalized output, a decode of exactly those samples, and timing that matches the declared
        //◆  conversion - followed by healthy work on the same owner and an owned retirement. Nothing here is
        //◆  conditional on what the native writer turns out to do: a refusal, a short series, an undecodable
        //◆  container or a differing sample timing is this unit's own failure to produce supported footage, and
        //◆  the actual native outcome is recorded by this case's own messages rather than accepted as a pass.
        //◆ The extent's own split is what makes the shape hard: EncodeTimeline.Represented resumes one tick
        //◆  after the first selected frame's coordinate, so interval 1 is ONE hundred-nanosecond unit long and
        //◆  round-half-up of it at this profile's container timescale is ZERO. That zero-length sample and the
        //◆  presentation it shares with its successor are stated literally below, so a green run records which
        //◆  container the muxer actually wrote instead of leaving the hazard unobserved.
        [Fact]
        public void Encode_TheRealLeadInGapShape_WritesEveryRepresentedIntervalAndDecodesWithMatchingTiming()
        {
            //◇ One container unit of this profile's own timescale, in hundred-nanosecond units, as in the
            //◇  disclosure and loss cases above.
            const long Unit = 2500;
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    var jpeg = new FramingRulesSubstitute();
                    MediaFoundationEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification product = EncodeJobsTestData.ProductVideo();
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();
                    //◇ The small real extent this unit's other native cases are recorded at, at the product
                    //◇  cadence: what this case addresses is sample timing, which the frame extent does not change.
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

                    //◆ The arrangement really is the producer's mixed-SourceKnown shape, established before
                    //◆  anything is encoded: a derived window bound whose source time is unestablished, reused
                    //◆  as the lead-in extent's own From, and the first selected frame's own established
                    //◆  Represented point as its To.
                    Assert.False(window.From.SourceKnown, "the arranged window bound is not the derived "
                        + "producer bound this case exists for");
                    Assert.True(frame.Represented.SourceKnown, "the arranged frame point is not the "
                        + "established selected point this case exists for");
                    Assert.Equal(window.From.ReceiptTick, window.Missing[0].From.ReceiptTick);
                    Assert.Equal(frame.Represented.ReceiptTick, window.Missing[0].To.ReceiptTick);

                    //◇ The pure, deterministic half of this case: the represented shape itself, provable
                    //◇  without any native call.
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

                    //◇ Only the two shown intervals read an image: the lead-in gap paints its own card.
                    Assert.Equal(2, jpeg.Calls().Length);

                    DecodeBackOutcome decoded = encoder.DecodeBack(ScratchTarget(roots, "exec-a", scratch),
                        represented.Length, Cut(time, 120), CancellationToken.None);
                    Assert.True(decoded.Status == DecodeBackStatus.Decoded, "the real lead-in output did not "
                        + "read back: " + decoded.Status + "; DecodedFrames=" + decoded.DecodedFrames
                        + "; NativeCall=" + (decoded.NativeCall ?? "(none)"));
                    Assert.Equal(represented.Length, decoded.DecodedFrames);
                    Assert.Equal(represented.Length, decoded.Samples.Length);
                    Assert.Equal(4000L, decoded.TimescaleHz);

                    //◆ The container this case's own arithmetic requires at timescale 4000: 3 seconds, then the
                    //◆  one-unit split as a ZERO-length sample, then the remainder - so the split's successor is
                    //◆  presented at the same point it is. These are written out here, not read from the
                    //◆  subject's model, and they are what makes the matching verdict below a real observation.
                    Assert.Equal(0L, decoded.Samples[1].Duration);
                    Assert.Equal(12000L, decoded.Samples[0].Duration);
                    Assert.Equal(decoded.Samples[0].Duration, decoded.Samples[1].Presentation);
                    Assert.Equal(decoded.Samples[1].Presentation, decoded.Samples[2].Presentation);
                    Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(represented, decoded));

                    //◆ Healthy followup on the SAME owner: the one-unit course left no wedged native state, and
                    //◆  the retirement is the owner's own, after real work rather than instead of it.
                    ImmutableArray<TimelineInterval> following;
                    DecodeBackOutcome after = EncodedSeries(roots, encoder, time, video, "exec-b", "job-after",
                        new[] { 12000 * Unit, 12000 * Unit }, out following);
                    Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(following, after));

                    Assert.Equal(EncoderRetirementStatus.Retired,
                        encoder.Retire(Cut(time, 240), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◆ Read direct case-owned relative files with recorded ContentBinding and timing; held frames preserve
        //◆ provenance.
        [Fact]
        public void Encode_RealJpegFramesHeldAndGapFinalizeAndDecodeWithExactSourceBindings()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    //◇ The real time provider, because this owner starts its real native thread and the
                    //◇  arrangement's owned retirement must be able to reach its own bound.
                    TimeProvider time = TimeProvider.System;
                    var jpeg = new FramingRulesSubstitute();
                    MediaFoundationEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification video = EncodeJobsTestData.ProductVideo();
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();

                    //◇ Two actual fresh JPEGs this case wrote, inside this execution's own frames folder,
                    //◇  bound to the exact bytes on disk. Nothing is donated and nothing is inlined.
                    const string FirstName = "frames/frame-000000000001.jpg";
                    const string SecondName = "frames/frame-000000000002.jpg";
                    byte[] firstBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", FirstName), 64, 48,
                        Color.FromArgb(0x20, 0x80, 0xC0), Color.FromArgb(0xC0, 0x40, 0x20));
                    byte[] secondBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", SecondName), 64, 48,
                        Color.FromArgb(0x30, 0xA0, 0x40), Color.FromArgb(0x80, 0x20, 0xB0));
                    Assert.True(firstBytes.Length <= capture.MaxJpegBytes);
                    Assert.True(secondBytes.Length <= capture.MaxJpegBytes);

                    //◇ One accepted window at exactly the product cadence: a quarter second of requested time
                    //◇  before the first image, then each image for its own quarter second, the second one HELD.
                    //◇  The pure timeline owner decides the intervals; this case never computes them itself.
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

                    //◇ One generous slice, so the healthy course is observed rather than a partial one.
                    EncodeSlice written = session.EncodeFor(TimeSpan.FromSeconds(90), Cut(time, 120), CancellationToken.None);
                    Assert.Equal(EncodeStatus.Started, written.Status);
                    Assert.Equal(represented.Length, written.FramesWritten);
                    Assert.True(written.AllFramesWritten);

                    EncodeOutcome finalized = session.Finalize(Cut(time, 120), CancellationToken.None);
                    Assert.Equal(EncodeStatus.Finalized, finalized.Status);
                    Assert.Equal(scratch, finalized.ScratchLocator);
                    Assert.Null(finalized.Failure);

                    //◇ Exactly the two accepted frames were read, in order, each submitted whole to the one
                    //◇  framing rule against bounds derived from the FROZEN capture terms, and the gap interval
                    //◇  read no frame at all. This is the source binding observed at the actual seam.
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

                    //◇ The source JPEGs are still exactly as written: encoding reads them and owns none of them.
                    Assert.Equal(firstBytes, File.ReadAllBytes(roots.InExecution("exec-a", FirstName)));
                    Assert.Equal(secondBytes, File.ReadAllBytes(roots.InExecution("exec-a", SecondName)));

                    //◇ An INDEPENDENT decoder, with its own MFStartup and its own reader, both owned by this
                    //◇  arrangement so their release is observed, establishes the sample count of the actual
                    //◇  output. The subject is not asked to confirm its own count.
                    //◇ The decoder reports the geometry it is ACTUALLY delivering, asked for again when it
                    //◇  says the current type changed. A provider is entitled to a padded coded frame and to a
                    //◇  visible region offset inside it, so what this case claims from it is the sample COUNT;
                    //◇  the geometry is only required to be self-consistent and to be able to contain the
                    //◇  product frame. The exact visible-region and pixel claims stay with the owed disclosure
                    //◇  case, and every observed field travels with each failure so a surprising provider
                    //◇  reports itself instead of needing another round of guessing.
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

                    //◇ Only then does the subject's own verification have to agree with that independent count,
                    //◇  and with the length and digest this case recomputed from the actual produced bytes.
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

                    //◇ The produced output survived its own verification unchanged.
                    Assert.Equal(producedBytes, File.ReadAllBytes(scratch));
                }
                catch (Exception thrown) { primary = thrown; }
                //◇ One boundary reports the primary fault and the owned cleanup evidence together. Retirement
                //◇  and the actual owner-thread join happen here on EVERY path, before any directory is removed,
                //◇  and unsettled native custody is reported rather than released.
                roots.Settle(primary);
            }
        }

        //◆ Real decoded samples establish count; garbage is undecodable, absent/foreign is unavailable, then healthy
        //◆ work.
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
                    MediaFoundationEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification video = EncodeJobsTestData.ProductVideo();
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();

                    //◇ One real three-interval output of exec-a and one real single-interval output of exec-b,
                    //◇  each from its OWN execution's own frames, so the two candidates below are genuinely
                    //◇  different media rather than one file under two names.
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

                    //◇ INDEPENDENT decoders establish each file's own sample count, so the subject is never
                    //◇  asked to confirm its own.
                    Assert.Equal(3, roots.OwnedDecoder().Decode(ownScratch, 5).Frames.Count);
                    Assert.Equal(1, roots.OwnedDecoder().Decode(otherScratch, 3).Frames.Count);

                    //◇ Asked for exactly what the file holds, this owner answers Decoded with that count and
                    //◇  the length and digest this case recomputed from the actual produced bytes.
                    DecodeBackOutcome decoded = encoder.DecodeBack(ScratchTarget(roots, "exec-a", ownScratch), 3,
                        Cut(time, 120), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Decoded, decoded.Status);
                    Assert.Equal(3, decoded.DecodedFrames);
                    Assert.Equal((long)ownProduced.Length, decoded.Binding.Length);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(ownProduced), decoded.Binding.Sha256);
                    Assert.Equal(3, decoded.Samples.Length);
                    Assert.True(decoded.TimescaleHz > 0);

                    //◇ Asked for one fewer, the SAME file is excess rather than a verified count: the answer
                    //◇  reports the samples actually counted and keeps its binding.
                    DecodeBackOutcome excess = encoder.DecodeBack(ScratchTarget(roots, "exec-a", ownScratch), 2,
                        Cut(time, 120), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.ExcessSamples, excess.Status);
                    Assert.Equal(3, excess.DecodedFrames);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(ownProduced), excess.Binding.Sha256);

                    //◇ Bytes whose own first box cannot fit the file are a positive container contradiction:
                    //◇  Undecodable, with the binding an actual read established, and no invented cause.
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

                    //◇ A correctly scoped name that was never written is a different fact again: nothing was
                    //◇  read, so there is no binding at all, and the answer names this owner's own file
                    //◇  operation with the not-found reason Windows actually returned.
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

                    //◇ The CASE publishes, because this component has no publication of its own. ONE published
                    //◇  spelling then names two different real files, one per execution, and each answer is
                    //◇  about its own target's own bytes: distinct counts and distinct digests.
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

                    //◇ None of the refusals above retained anything: the first candidate verifies again on the
                    //◇  same owner, unchanged, and its own bytes are still exactly as produced.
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

        //◆ Exercise the actual file/session exclusion; an arbitrary requested count is not decode evidence.
        //◆ What this owner establishes about a count is a MEASUREMENT of the bytes it read, never a verdict on
        //◆  completeness: a decoded count under the requested one is reported as itself, and whether that count
        //◆  is the accepted job's own expected one is settled by the accepting Protocol, which consumes the
        //◆  EncodeTimeline computation for it, not here.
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
                    MediaFoundationEncoder encoder = roots.OwnedEncoder(time, jpeg);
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

                    //◇ One earlier real output, finished and released, so the live session below is the only
                    //◇  thing that can account for a refusal.
                    string finished = roots.ScratchLocator("attempt-finished.mp4");
                    byte[] finishedBytes = Produced(encoder, time, EncodeJobsTestData.Job(roots.SourceRoot,
                        "exec-a", "act-1", "job-1", "attempt-1", finished, video, capture, window));
                    Assert.Equal(represented.Length,
                        roots.OwnedDecoder().Decode(finished, represented.Length + 2).Frames.Count);

                    //◇ A second job is opened and left LIVE: its own sink holds its own file.
                    string live = roots.ScratchLocator("attempt-live.mp4");
                    IEncodeSession session;
                    Assert.Equal(EncodeStatus.Started, encoder.Begin(
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-2", "attempt-2",
                            live, video, capture, window),
                        Cut(time, 120), CancellationToken.None, out session).Status);
                    Assert.True(OwnedEncoderRootsSetup.FilePresent(live));

                    //◇ The file that live session is writing may be read back by it alone: a verification of
                    //◇  that exact file is refused with nothing read at all - no binding, no count and no named
                    //◇  cause, because no file operation and no native call was ever submitted for it.
                    DecodeBackOutcome busy = encoder.DecodeBack(ScratchTarget(roots, "exec-a", live),
                        represented.Length, Cut(time, 120), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Busy, busy.Status);
                    Assert.Null(busy.Binding);
                    Assert.Equal(0, busy.DecodedFrames);
                    Assert.True(busy.Samples.IsDefault);
                    Assert.Equal(0L, busy.TimescaleHz);
                    Assert.Null(busy.NativeCall);
                    Assert.False(busy.NativeHResult.HasValue);

                    //◇ The exclusion is that FILE's, not this owner's: with the same session still live, the
                    //◇  earlier finished output is read back healthily, so the refusal above is attributable to
                    //◇  the live session's own file rather than to the owner being occupied at all.
                    DecodeBackOutcome other = encoder.DecodeBack(ScratchTarget(roots, "exec-a", finished),
                        represented.Length, Cut(time, 120), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Decoded, other.Status);
                    Assert.Equal(represented.Length, other.DecodedFrames);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(finishedBytes), other.Binding.Sha256);

                    //◇ That session then writes and finalizes its own output, undisturbed by the refusal.
                    Assert.True(session.EncodeFor(TimeSpan.FromSeconds(90), Cut(time, 120),
                        CancellationToken.None).AllFramesWritten);
                    Assert.Equal(EncodeStatus.Finalized,
                        session.Finalize(Cut(time, 120), CancellationToken.None).Status);
                    byte[] liveBytes = File.ReadAllBytes(live);
                    Assert.Equal(represented.Length,
                        roots.OwnedDecoder().Decode(live, represented.Length + 2).Frames.Count);

                    //◇ Once that session has actually ended, the very same file is readable by this owner.
                    DecodeBackOutcome released = encoder.DecodeBack(ScratchTarget(roots, "exec-a", live),
                        represented.Length, Cut(time, 120), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Decoded, released.Status);
                    Assert.Equal(represented.Length, released.DecodedFrames);
                    Assert.Equal((long)liveBytes.Length, released.Binding.Length);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(liveBytes), released.Binding.Sha256);

                    //◇ A requested count is not evidence about the bytes: asked for seven samples, this owner
                    //◇  answers with the three it actually counted and the three sample timings it actually
                    //◇  read, and never echoes the request. Deciding whether three is the accepted job's own
                    //◇  expected count is settled by the accepting Protocol, so none is manufactured here.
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

        //◆ Same job ID on another execution is distinct; observe a positive wait and later healthy progress.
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
                    MediaFoundationEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification video = EncodeJobsTestData.ProductVideo();
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();

                    //◇ One real frame per job, each inside its OWN execution's frames folder.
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

                    //◇ The SAME merged job identity and attempt identity on ANOTHER execution: to this owner
                    //◇  that is a distinct job, with its own frames and its own scratch locator.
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

                    //◇ The EXACT retry is served by the session this owner already holds: the very same
                    //◇  object comes back, so no second session was created and no second native sink was
                    //◇  opened over the one file that session is writing.
                    IEncodeSession retried;
                    EncodeOutcome again = encoder.Begin(held, Cut(time, 120), CancellationToken.None, out retried);
                    Assert.Equal(EncodeStatus.Started, again.Status);
                    Assert.Same(first, retried);
                    Assert.Equal(heldScratch, again.ScratchLocator);
                    Assert.Null(again.Failure);
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(otherScratch));

                    //◇ The other attempt waits: the same job and attempt identity on another execution is a
                    //◇  distinct job, refused while this one is held, and it acquires nothing of its own.
                    IEncodeSession refusedSession;
                    EncodeOutcome busy = encoder.Begin(other, Cut(time, 120), CancellationToken.None, out refusedSession);
                    Assert.Equal(EncodeStatus.Busy, busy.Status);
                    Assert.Null(refusedSession);
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(otherScratch));
                    Assert.Empty(jpeg.Calls());

                    //◇ Its own terminal answer, through the session the retry returned, is what releases this
                    //◇  owner. An abandoned job leaves its own partial scratch behind for later removal.
                    EncodeOutcome ended = retried.Abandon(Cut(time, 120), CancellationToken.None);
                    Assert.Equal(EncodeStatus.Abandoned, ended.Status);
                    Assert.True(OwnedEncoderRootsSetup.FilePresent(heldScratch));

                    //◇ Only after that ACTUAL release does the other attempt begin, on the SAME encoder owner
                    //◇  with no full-owner retirement in between, and it is a different session.
                    IEncodeSession second;
                    EncodeOutcome otherOpened = encoder.Begin(other, Cut(time, 120), CancellationToken.None, out second);
                    Assert.Equal(EncodeStatus.Started, otherOpened.Status);
                    Assert.NotNull(second);
                    Assert.NotSame(first, second);
                    Assert.Equal(otherScratch, otherOpened.ScratchLocator);

                    //◇ And it progresses healthily to a real finalized output of its own.
                    EncodeSlice written = second.EncodeFor(TimeSpan.FromSeconds(90), Cut(time, 120), CancellationToken.None);
                    Assert.Equal(EncodeStatus.Started, written.Status);
                    Assert.True(written.AllFramesWritten);
                    Assert.Equal(EncodeStatus.Finalized, second.Finalize(Cut(time, 120), CancellationToken.None).Status);

                    //◇ Exactly the second job's own frame was read, so the reuse read its own source and not
                    //◇  the held job's, and an INDEPENDENT decoder establishes that real media came out.
                    FramingRulesSubstitute.Submitted[] submitted = jpeg.Calls();
                    Assert.Equal(1, submitted.Length);
                    Assert.Equal(otherBytes.Length, submitted[0].Length);
                    DecodedNv12 decoded = roots.OwnedDecoder().Decode(otherScratch, otherLine.Length + 2);
                    Assert.Equal(otherLine.Length, decoded.Frames.Count);

                    //◇ The physical owner end, once: every native call, callback and context teardown plus the
                    //◇  actual owner-thread join. Full retirement is permanent closing, not a per-job reset.
                    Assert.Equal(EncoderRetirementStatus.Retired, encoder.Retire(Cut(time, 120), CancellationToken.None).Status);
                    IEncodeSession afterRetirement;
                    Assert.Equal(EncodeStatus.Busy,
                        encoder.Begin(other, Cut(time, 120), CancellationToken.None, out afterRetirement).Status);
                    Assert.Null(afterRetirement);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◆ A real held file/native boundary establishes entry; watchdog and release drain even after assertion failure.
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
                    MediaFoundationEncoder encoder = roots.OwnedEncoder(clock, jpeg);
                    string framePath;
                    EncodeJob job = HeldFrameJob(roots, "job-1", "attempt-1", out framePath);
                    IEncodeSession session;
                    Assert.Equal(EncodeStatus.Started,
                        encoder.Begin(job, Cut(clock, 30), CancellationToken.None, out session).Status);

                    //◇ The hold is taken before any slice is submitted, so this owner's own first frame read
                    //◇  is the open that enters it.
                    hold = FileOpenOplock.Open(framePath);
                    EncodeSlice unfinished = HeldSliceAtFileEntry(roots, clock, session, Cut(clock, 30), hold,
                        "the held slice's caller", null);

                    //◇ The caller answers at its own cut, claiming no progress, while the call itself is still
                    //◇  acting at the file: nothing was read, so nothing was submitted to the framing rule.
                    Assert.Equal(EncodeStatus.Unfinished, unfinished.Status);
                    Assert.Equal(0, unfinished.FramesWritten);
                    Assert.False(unfinished.AllFramesWritten);
                    Assert.Empty(jpeg.Calls());

                    //◇ The original session is retained as this owner's own: an exact retry is served by that
                    //◇  very object, and it opens no second sink over the file that session is writing.
                    IEncodeSession retried;
                    EncodeOutcome again = encoder.Begin(job, Cut(clock, 30), CancellationToken.None, out retried);
                    Assert.Equal(EncodeStatus.Started, again.Status);
                    Assert.Same(session, retried);

                    //◇ Releasing the real hold lets that call finish on its own, and its answer belongs to THAT
                    //◇  operation: the next admitted slice of this exact session is handed the established
                    //◇  answer instead of doing the work again - which is observable because the frame is still
                    //◇  unread and nothing has been written.
                    hold.Close();
                    EncodeSlice acked = session.EncodeFor(TimeSpan.FromSeconds(120), Cut(clock, 30),
                        CancellationToken.None);
                    Assert.Equal(EncodeStatus.Started, acked.Status);
                    Assert.Equal(0, acked.FramesWritten);
                    Assert.False(acked.AllFramesWritten);
                    Assert.Empty(jpeg.Calls());

                    //◇ Only then does fresh work happen on that same session, through to a real output.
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
                //◇ The hold is released on EVERY path before cleanup, so a case that failed mid-course cannot
                //◇  leave this owner's own call blocked at the file while its retirement is awaited.
                if (hold != null) hold.Close();
                roots.Settle(primary);
            }
        }

        //◆ Frozen width/height/JPEG byte limits are real input bounds, not a fictional managed-memory reservation.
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
                    MediaFoundationEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification video = EncodeJobsTestData.ProductVideo();
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();
                    //◇ The frozen individual-JPEG bound this case addresses, written out so the two files
                    //◇  below are built against the actual product value and not against the subject's reading.
                    Assert.Equal(196608L, capture.MaxJpegBytes);

                    //◇ Two real decodable JPEGs of this execution's own folder whose file lengths differ by
                    //◇  exactly ONE byte, at and one over the frozen bound. Both are images a provider can
                    //◇  decode, so neither arm's outcome can be attributed to unusable bytes.
                    const string ExactName = "frames/frame-000000000001.jpg";
                    const string OverName = "frames/frame-000000000002.jpg";
                    byte[] exact = roots.WriteOwnedJpegOfExactly(roots.InExecution("exec-a", ExactName),
                        (int)capture.MaxJpegBytes, 64, 48,
                        Color.FromArgb(0x26, 0x86, 0xC6), Color.FromArgb(0xC6, 0x46, 0x26));
                    byte[] over = roots.WriteOwnedJpegOfExactly(roots.InExecution("exec-a", OverName),
                        (int)capture.MaxJpegBytes + 1, 64, 48,
                        Color.FromArgb(0x36, 0xA6, 0x46), Color.FromArgb(0x86, 0x26, 0xB6));
                    Assert.Equal(capture.MaxJpegBytes, (long)exact.Length);
                    Assert.Equal(capture.MaxJpegBytes + 1L, (long)over.Length);

                    //◇ The frame exactly at the bound encodes: the one framing rule receives the whole payload
                    //◇  against bounds derived from the frozen capture terms, and a real output is finalized.
                    WindowFact exactWindow = EncodeJobsTestData.Window("w1", "exec-a", 0L, 2500000L,
                        EncodeJobsTestData.Frame(0L, ExactName, exact.Length, OwnedEncoderRootsSetup.Digest(exact)));
                    ImmutableArray<TimelineInterval> represented =
                        EncodeTimeline.Represented(ImmutableArray.Create(exactWindow));
                    Assert.Equal(1, represented.Length);
                    string exactScratch = roots.ScratchLocator("attempt-1.mp4");
                    IEncodeSession session;
                    Assert.Equal(EncodeStatus.Started, encoder.Begin(
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1", "attempt-1",
                            exactScratch, video, capture, exactWindow),
                        Cut(time, 120), CancellationToken.None, out session).Status);
                    EncodeSlice written = session.EncodeFor(TimeSpan.FromSeconds(90), Cut(time, 120),
                        CancellationToken.None);
                    Assert.Equal(EncodeStatus.Started, written.Status);
                    Assert.Equal(represented.Length, written.FramesWritten);
                    Assert.True(written.AllFramesWritten);
                    Assert.Equal(EncodeStatus.Finalized,
                        session.Finalize(Cut(time, 120), CancellationToken.None).Status);
                    FramingRulesSubstitute.Submitted[] admitted = jpeg.Calls();
                    Assert.Equal(1, admitted.Length);
                    Assert.Equal(exact.Length, admitted[0].Length);
                    Assert.Equal(capture.MaxJpegBytes, admitted[0].MaxBytes);
                    Assert.Equal(capture.FrameWidth, admitted[0].MaxWidth);
                    Assert.Equal(capture.FrameHeight, admitted[0].MaxHeight);
                    Assert.Equal(represented.Length,
                        roots.OwnedDecoder().Decode(exactScratch, represented.Length + 2).Frames.Count);

                    //◇ One byte over the same bound is a definite refusal of the selected frame. It is not a
                    //◇  Begin refusal: this job is admitted and its own sink is opened, and the bound is what
                    //◇  stops the slice.
                    WindowFact overWindow = EncodeJobsTestData.Window("w2", "exec-a", 0L, 2500000L,
                        EncodeJobsTestData.Frame(0L, OverName, over.Length, OwnedEncoderRootsSetup.Digest(over)));
                    Assert.Equal(1, EncodeTimeline.Represented(ImmutableArray.Create(overWindow)).Length);
                    string overScratch = roots.ScratchLocator("attempt-2.mp4");
                    IEncodeSession refusedSession;
                    Assert.Equal(EncodeStatus.Started, encoder.Begin(
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-2", "attempt-2",
                            overScratch, video, capture, overWindow),
                        Cut(time, 120), CancellationToken.None, out refusedSession).Status);
                    Assert.True(OwnedEncoderRootsSetup.FilePresent(overScratch));
                    EncodeSlice stopped = refusedSession.EncodeFor(TimeSpan.FromSeconds(90), Cut(time, 120),
                        CancellationToken.None);
                    Assert.Equal(EncodeStatus.Failed, stopped.Status);
                    Assert.Equal(0, stopped.FramesWritten);
                    Assert.False(stopped.AllFramesWritten);

                    //◇ The framing rule received NOTHING for this frame and no image was decoded: the bound is
                    //◇  read from the accepted binding before the file is opened at all. The one recorded
                    //◇  submission is still the admitted frame's.
                    Assert.Equal(1, jpeg.Calls().Length);
                    Assert.Equal(over, File.ReadAllBytes(roots.InExecution("exec-a", OverName)));

                    //◇ Its own ending carries that exact established cause, and no native fact with it.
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

        //◆ Actual case-owned foreign execution/path counterexamples cannot borrow source bytes or touch unrelated
        //◆ files.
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
                    MediaFoundationEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification video = EncodeJobsTestData.ProductVideo();
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();

                    //◇ Two real frames this case wrote, one in each execution's own folder. Every foreign arm
                    //◇  below declares the FOREIGN file's own exact length and digest, so a body that followed
                    //◇  the name would find bytes that satisfy its binding and encode them: the refusal cannot
                    //◇  be an accident of a mismatched binding.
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
                    //◇ Two locators outside the configured scratch root: one traverses out of it onto a real
                    //◇  sibling root, the other names the source root directly. Each is a full path, so only
                    //◇  its scope can account for the refusal.
                    string escapingScratch = Path.Combine(roots.Scratch, "..", "escaped-attempt.mp4");
                    string sourceRootScratch = Path.Combine(roots.Source, "escaped-attempt.mp4");

                    EncodeJob[] refusedJobs =
                    {
                        //◇ A frame name that climbs out of its own execution's folder onto the foreign file.
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1", "attempt-1",
                            scratch, video, capture, EncodeJobsTestData.Window("w1", "exec-a", 0L, 2500000L,
                                EncodeJobsTestData.Frame(0L, "../exec-b/frames/frame-000000000001.jpg",
                                    foreignBytes.Length, foreignDigest))),
                        //◇ The foreign file's own absolute path as a frame name.
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1", "attempt-1",
                            scratch, video, capture, EncodeJobsTestData.Window("w1", "exec-a", 0L, 2500000L,
                                EncodeJobsTestData.Frame(0L, foreignFile, foreignBytes.Length, foreignDigest))),
                        //◇ An alternate-stream form of this execution's own frame name.
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1", "attempt-1",
                            scratch, video, capture, EncodeJobsTestData.Window("w1", "exec-a", 0L, 2500000L,
                                EncodeJobsTestData.Frame(0L, FrameName + ":alt", ownBytes.Length, ownDigest))),
                        //◇ A window whose command names another execution than the job it is carried in.
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1", "attempt-1",
                            scratch, video, capture, EncodeJobsTestData.Window("w1", "exec-b", 0L, 2500000L,
                                EncodeJobsTestData.Frame(0L, FrameName, ownBytes.Length, ownDigest))),
                        //◇ An execution identity that is a relative path rather than a contained name.
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a/../exec-b", "act-1", "job-1",
                            "attempt-1", scratch, video, capture,
                            EncodeJobsTestData.Window("w1", "exec-a/../exec-b", 0L, 2500000L,
                                EncodeJobsTestData.Frame(0L, FrameName, ownBytes.Length, ownDigest))),
                        //◇ This job's own frame with a scratch locator that traverses out of the scratch root.
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1", "attempt-1",
                            escapingScratch, video, capture, ownWindow),
                        //◇ The same, with a scratch locator inside the sibling source root.
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1", "attempt-1",
                            sourceRootScratch, video, capture, ownWindow)
                    };
                    foreach (EncodeJob refusedJob in refusedJobs)
                    {
                        IEncodeSession none;
                        EncodeOutcome answer = encoder.Begin(refusedJob, Cut(time, 120), CancellationToken.None,
                            out none);
                        Assert.True(answer.Status == EncodeStatus.Failed,
                            "expected the declared pre-native refusal for scratch " + refusedJob.ScratchLocator
                            + " and frame " + refusedJob.Windows[0].Frames[0].RelativePath + ", observed "
                            + answer.Status + "; Failure=" + (answer.Failure ?? "(none)"));
                        Assert.Null(none);
                        Assert.NotNull(answer.Failure);
                        //◇ Nothing was submitted, so no native cause is invented for any of them.
                        Assert.Null(answer.NativeCall);
                        Assert.False(answer.NativeHResult.HasValue);
                    }

                    //◇ No frame was consulted and no file was written anywhere: not at the admissible locator,
                    //◇  not at either escaping one, and the foreign execution's own bytes are untouched.
                    Assert.Empty(jpeg.Calls());
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(scratch));
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(Path.GetFullPath(escapingScratch)));
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(sourceRootScratch));
                    Assert.Equal(foreignBytes, File.ReadAllBytes(foreignFile));

                    //◇ The same owner, the same scratch locator and this execution's own frame then progress
                    //◇  to a real finalized output, so every refusal above is attributable to the name it
                    //◇  carried rather than to a spent owner or an unreadable frame.
                    IEncodeSession session;
                    EncodeOutcome opened = encoder.Begin(EncodeJobsTestData.Job(roots.SourceRoot, "exec-a",
                        "act-1", "job-1", "attempt-1", scratch, video, capture, ownWindow),
                        Cut(time, 120), CancellationToken.None, out session);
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

        //◆ Digest/length mismatch stays distinct from sharing or temporary I/O, and a healthy exact frame can progress.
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
                    MediaFoundationEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification video = EncodeJobsTestData.ProductVideo();
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();

                    //◇ One real frame of this execution, and a second real frame whose digest is a genuine
                    //◇  foreign one, so the mismatching arm below declares a well-formed digest of actual
                    //◇  bytes rather than an obviously invented string.
                    const string FrameName = "frames/frame-000000000001.jpg";
                    const string OtherName = "frames/frame-000000000002.jpg";
                    string framePath = roots.InExecution("exec-a", FrameName);
                    byte[] frameBytes = roots.WriteOwnedJpeg(framePath, 64, 48,
                        Color.FromArgb(0x2A, 0x8A, 0xCA), Color.FromArgb(0xCA, 0x4A, 0x2A));
                    byte[] otherBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", OtherName), 64, 48,
                        Color.FromArgb(0x3A, 0xAA, 0x4A), Color.FromArgb(0x8A, 0x2A, 0xBA));
                    string frameDigest = OwnedEncoderRootsSetup.Digest(frameBytes);
                    //◇ The digest of this frame's own first bytes, one short of the file, so the arm that
                    //◇  declares a shorter length is contradicted by the extra byte alone and not by a digest.
                    var prefix = new byte[frameBytes.Length - 1];
                    Array.Copy(frameBytes, prefix, prefix.Length);

                    //◇ Three definite contradictions of the accepted binding, each its own job on this owner.
                    //◇  Each one FAILS the session, which is what lets the next job be admitted at all, and
                    //◇  each names the exact cause this owner established.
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
                        //◇ Its own ending carries that established cause, and invents no native fact.
                        EncodeOutcome ended = bad.Finalize(Cut(time, 120), CancellationToken.None);
                        Assert.Equal(EncodeStatus.Failed, ended.Status);
                        Assert.Equal(causes[i], ended.Failure);
                        Assert.Null(ended.NativeCall);
                        Assert.False(ended.NativeHResult.HasValue);
                    }

                    //◇ None of those reached the framing rule: a contradicted binding is decided on the bytes'
                    //◇  own length and digest before any representation is submitted. The source file is also
                    //◇  exactly as this case wrote it, so a refused frame is never consumed or repaired.
                    Assert.Empty(jpeg.Calls());
                    Assert.Equal(frameBytes, File.ReadAllBytes(framePath));

                    //◇ The exact accepted binding, with the frame file held by a real competing holder that
                    //◇  denies readers. Nothing is wrong with the accepted work, so this is a DEFERRAL.
                    WindowFact exact = EncodeJobsTestData.Window("w1", "exec-a", 0L, 2500000L,
                        EncodeJobsTestData.Frame(0L, FrameName, frameBytes.Length, frameDigest));
                    string deferred = roots.ScratchLocator("attempt-deferred.mp4");
                    IEncodeSession session;
                    Assert.Equal(EncodeStatus.Started, encoder.Begin(
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-exact", "attempt-1",
                            deferred, video, capture, exact),
                        Cut(time, 120), CancellationToken.None, out session).Status);
                    using (File.Open(framePath, FileMode.Open, FileAccess.Read, FileShare.None))
                    {
                        EncodeSlice held = session.EncodeFor(TimeSpan.FromSeconds(90), Cut(time, 120),
                            CancellationToken.None);
                        Assert.True(held.Status == EncodeStatus.Unavailable, "expected Unavailable while the "
                            + "frame file was held against readers, observed " + held.Status);
                        Assert.Equal(0, held.FramesWritten);
                        Assert.False(held.AllFramesWritten);
                        //◇ The read never completed, so nothing was submitted to the framing rule either.
                        Assert.Empty(jpeg.Calls());

                        //◇ And this is where a deferral differs from a failure: the session was NOT ended, so
                        //◇  it still holds this owner and another job is refused. The three arms above each
                        //◇  released the owner, which is how their next job was admitted at all.
                        IEncodeSession none;
                        EncodeOutcome refused = encoder.Begin(EncodeJobsTestData.Job(roots.SourceRoot, "exec-a",
                            "act-1", "job-other", "attempt-1", roots.ScratchLocator("attempt-other.mp4"),
                            video, capture, exact), Cut(time, 120), CancellationToken.None, out none);
                        Assert.Equal(EncodeStatus.Busy, refused.Status);
                        Assert.Null(none);
                        Assert.False(OwnedEncoderRootsSetup.FilePresent(
                            roots.ScratchLocator("attempt-other.mp4")));
                    }

                    //◇ Once that holder has let go, the SAME session reads its exact frame and completes, so
                    //◇  the deferral certified nothing and cost this attempt nothing.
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

        //◆ No invented decoding cause; actual teardown and subsequent different-job progress are both observed.
        [Fact]
        public void OpaqueImageDecodeFailureStaysUnavailableUntilActualCleanupAllowsHealthyWork()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    TimeProvider time = TimeProvider.System;
                    var jpeg = new FramingRulesSubstitute();
                    MediaFoundationEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification video = EncodeJobsTestData.ProductVideo();
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();

                    //◇ Bytes that satisfy everything this owner establishes about an accepted frame - a
                    //◇  bounded length, its own exact digest, and an admitted representation, since they open
                    //◇  with the capture marker the framing rule inspects - and that the actual image decoder
                    //◇  can still make nothing of. The provider's refusal of such bytes says nothing about the
                    //◇  accepted work, so it must not be reported as a contradiction of it.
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
                    IEncodeSession session;
                    Assert.Equal(EncodeStatus.Started, encoder.Begin(
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1", "attempt-1",
                            scratch, video, capture, opaqueWindow),
                        Cut(time, 120), CancellationToken.None, out session).Status);
                    EncodeSlice stopped = session.EncodeFor(TimeSpan.FromSeconds(90), Cut(time, 120),
                        CancellationToken.None);
                    Assert.True(stopped.Status == EncodeStatus.Unavailable, "an opaque image refusal must stay "
                        + "unavailability of the attempt, observed " + stopped.Status + " with "
                        + stopped.FramesWritten + " written");
                    Assert.Equal(0, stopped.FramesWritten);
                    Assert.False(stopped.AllFramesWritten);

                    //◇ The framing rule DID admit these bytes, exactly once and whole, so what refused them is
                    //◇  the image decode and not the representation check.
                    FramingRulesSubstitute.Submitted[] inspected = jpeg.Calls();
                    Assert.Equal(1, inspected.Length);
                    Assert.Equal(opaqueBytes.Length, inspected[0].Length);
                    Assert.Equal(0xFF, inspected[0].First);
                    Assert.Equal(0xD8, inspected[0].Second);

                    //◇ Finalizing does not convert that retained uncertainty into a completion: the same
                    //◇  unavailability comes back with the provider's own reason and NO native fact, because a
                    //◇  managed image decode is neither a Media Foundation call nor an HRESULT this owner saw.
                    EncodeOutcome notFinalized = session.Finalize(Cut(time, 120), CancellationToken.None);
                    Assert.Equal(EncodeStatus.Unavailable, notFinalized.Status);
                    Assert.NotNull(notFinalized.Failure);
                    Assert.Null(notFinalized.NativeCall);
                    Assert.False(notFinalized.NativeHResult.HasValue);

                    //◇ Nor is the attempt over: until an ACTUAL terminal releases it, this session still holds
                    //◇  this owner and another job acquires nothing.
                    string blocked = roots.ScratchLocator("attempt-blocked.mp4");
                    IEncodeSession none;
                    Assert.Equal(EncodeStatus.Busy, encoder.Begin(
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-2", "attempt-2",
                            blocked, video, capture, opaqueWindow),
                        Cut(time, 120), CancellationToken.None, out none).Status);
                    Assert.Null(none);
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(blocked));

                    //◇ Its own abandonment is that actual cleanup, and it carries the very cause the attempt
                    //◇  established rather than a fresh one; its partial file stays for a later removal and
                    //◇  the opaque input is left exactly as this case wrote it.
                    EncodeOutcome ended = session.Abandon(Cut(time, 120), CancellationToken.None);
                    Assert.Equal(EncodeStatus.Abandoned, ended.Status);
                    Assert.Equal(notFinalized.Failure, ended.Failure);
                    Assert.Null(ended.NativeCall);
                    Assert.True(OwnedEncoderRootsSetup.FilePresent(scratch));
                    Assert.Equal(opaqueBytes, File.ReadAllBytes(opaqueFile));

                    //◇ Only then does a DIFFERENT job, with a frame the decoder can actually read, progress to
                    //◇  a real finalized output on this same owner.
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

        //◆ Observe profile/container and full decode under the same held input; never verify from a header or hash
        //◆ alone.
        //◆ What this owner answers about a truncated container is Undecodable with that file's own binding. It
        //◆  is not a completeness verdict: deciding whether a decoded count is the accepted job's expected one
        //◆  is settled by the accepting Protocol, which consumes the EncodeTimeline computation for it, so this
        //◆  case claims the measurement and not a qualification.
        //◆ Scope: the truncation arms are valid only for an output whose top-level boxes tile the whole file
        //◆  with 'moov' last, which this case establishes positively below before it truncates anything. That
        //◆  is this sink's observed layout on this host, not a general MPEG-4 fact or every sink's layout.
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
                    MediaFoundationEncoder encoder = roots.OwnedEncoder(time, jpeg);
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

                    //◇ One real complete output, and an INDEPENDENT decoder's own count of it.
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

                    //◇ The prerequisite this case's truncation depends on, established positively on the
                    //◇  actual produced bytes: the top-level boxes tile the whole file and the LAST of them is
                    //◇  the metadata box the verification requires, so taking bytes off the end takes them out
                    //◇  of that box. A different layout fails here instead of quietly changing the claim.
                    string finalBox = FinalTopLevelBoxType(produced);
                    Assert.True(finalBox == "moov", "this case truncates into the final top-level box and "
                        + "needs that box to be 'moov'; observed '"
                        + (finalBox ?? "(top-level boxes do not tile this file)") + "' in " + produced.Length
                        + " produced bytes");

                    //◇ Two prefixes of those very bytes: one byte short, and half the file. Each carries the
                    //◇  SAME leading container and profile bytes as the complete output, so neither refusal can
                    //◇  be attributed to an unrecognised format - only to the body that is not there.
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
                        //◇ A prefix of a container is not a container: this is the file's own boxes
                        //◇  contradicting it, not a provider failure, so nothing is named as having failed.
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
                        //◇ The bytes WERE read whole and hashed: a complete binding is established and is
                        //◇  still not a qualification, and it is the prefix's own binding, never the
                        //◇  complete output's.
                        Assert.Equal((long)prefixBytes[i].Length, answer.Binding.Length);
                        Assert.Equal(OwnedEncoderRootsSetup.Digest(prefixBytes[i]), answer.Binding.Sha256);
                        Assert.NotEqual(complete.Binding.Sha256, answer.Binding.Sha256);
                    }

                    //◇ The complete output is still complete, on the same owner, after both refusals.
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

        //◆ A moov body over 1 MiB + 64 bytes per expected sample is Unavailable with its independently hashed binding.
        //◆ Expected count zero and a 1 MiB + 73-byte whole file cross that bound; a healthy decode must still follow.
        [Fact]
        public void DecodeBack_OverMetadataBoundIsUnavailableWithActualBindingThenHealthyWorkProgresses()
        {
            //◆ The ceiling this case addresses, written out: one mebibyte plus sixty-four bytes for each
            //◆  sample the request bounds, where an expected count of zero still bounds one sample. A moov
            //◆  body of 1048641 bytes is therefore one byte over it and 1048640 bytes is exactly at it.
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
                    MediaFoundationEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification video = EncodeJobsTestData.ProductVideo();
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();

                    //◇ Two containers of one top-level metadata box each, differing by a single body byte
                    //◇  across that ceiling. The whole over-bound file is 1 MiB + 73 bytes, which is the
                    //◇  smallest file whose own metadata box exceeds the bound at an expected count of zero.
                    byte[] overBytes = SingleMoovFile(CeilingAtZeroExpected + 1);
                    byte[] atBytes = SingleMoovFile(CeilingAtZeroExpected);
                    Assert.Equal(MetadataFloorBytes + 73, (long)overBytes.Length);
                    Assert.Equal(MetadataFloorBytes + 72, (long)atBytes.Length);
                    string overFile = roots.WriteOwnedFile(roots.ScratchLocator("over-metadata.mp4"), overBytes);
                    string atFile = roots.WriteOwnedFile(roots.ScratchLocator("at-metadata.mp4"), atBytes);

                    //◇ Over the bound, the body is never materialized, so this owner reports unavailability -
                    //◇  and reports it WITH the binding its own whole-file read established, because the bytes
                    //◇  were read and hashed before the walk declined them. Nothing is named as having failed:
                    //◇  a bound this owner declined to cross is an absence of a fact, not a provider error.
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

                    //◇ Exactly AT the ceiling the same shape IS materialized, so the answer becomes one about
                    //◇  its contents instead: a metadata box carrying no video track positively contradicts
                    //◇  the container. One body byte therefore separates a declined bound from a read verdict,
                    //◇  which is what makes the bound itself observable.
                    DecodeBackOutcome read = encoder.DecodeBack(ScratchTarget(roots, "exec-a", atFile), 0,
                        Cut(time, 120), CancellationToken.None);
                    Assert.True(read.Status == DecodeBackStatus.Undecodable, "a metadata body of exactly "
                        + CeilingAtZeroExpected + " bytes is within the ceiling and must be read, observed "
                        + read.Status + "; NativeCall=" + (read.NativeCall ?? "(none)"));
                    Assert.Equal((long)atBytes.Length, read.Binding.Length);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(atBytes), read.Binding.Sha256);
                    Assert.Equal(0, read.DecodedFrames);

                    //◇ And the ceiling is the REQUEST's, not the file's: the very same over-bound file lies
                    //◇  within the ceiling once two samples are expected, so it is read and contradicted
                    //◇  rather than declined. The binding is unchanged, because the bytes are unchanged.
                    DecodeBackOutcome wider = encoder.DecodeBack(ScratchTarget(roots, "exec-a", overFile), 2,
                        Cut(time, 120), CancellationToken.None);
                    Assert.True(wider.Status == DecodeBackStatus.Undecodable, "the same file is within the "
                        + "ceiling for two expected samples, observed " + wider.Status);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(overBytes), wider.Binding.Sha256);
                    Assert.Equal(overBytes, File.ReadAllBytes(overFile));
                    Assert.Equal(atBytes, File.ReadAllBytes(atFile));
                    //◇ No frame was read on any of those courses.
                    Assert.Empty(jpeg.Calls());

                    //◇ Then healthy work on the same owner: a real produced output decodes to the exact count
                    //◇  an independent decoder establishes, with the binding this case recomputed.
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

        //◆ Use a real entered boundary, preserve the original attempt, and release under an independent cleanup bound.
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
                    MediaFoundationEncoder encoder = roots.OwnedEncoder(clock, jpeg);
                    string framePath;
                    EncodeJob job = HeldFrameJob(roots, "job-1", "attempt-1", out framePath);
                    EncodeJob foreign = HeldFrameJob(roots, "job-2", "attempt-2", out framePath);
                    //◇ Bytes under the scratch root this owner could verify at once if nothing reserved it,
                    //◇  so a refusal of THEM is the reservation and not a verdict about their content.
                    var garbageBytes = new byte[16];
                    for (int i = 0; i < garbageBytes.Length; i++) garbageBytes[i] = 0xFF;
                    string garbage = roots.WriteOwnedFile(roots.ScratchLocator("garbage.mp4"), garbageBytes);

                    IEncodeSession session;
                    Assert.Equal(EncodeStatus.Started,
                        encoder.Begin(job, Cut(clock, 30), CancellationToken.None, out session).Status);
                    hold = FileOpenOplock.Open(framePath);
                    EncodeSlice unfinished = HeldSliceAtFileEntry(roots, clock, session, Cut(clock, 30), hold,
                        "the held slice's caller", () =>
                        {
                            //◇ WHILE that call is acting at the file: another job acquires nothing at all.
                            IEncodeSession none;
                            EncodeOutcome busy = encoder.Begin(foreign, Cut(clock, 30), CancellationToken.None,
                                out none);
                            Assert.Equal(EncodeStatus.Busy, busy.Status);
                            Assert.Null(none);
                            Assert.False(OwnedEncoderRootsSetup.FilePresent(foreign.ScratchLocator));
                        });
                    Assert.Equal(EncodeStatus.Unfinished, unfinished.Status);

                    //◆ After the real hold is released the call returns late, and this owner is still owed to
                    //◆  that one operation: whether its tail is acting or its reply is retained, another job is
                    //◆  refused and an unrelated verification is refused with it. The ack is what releases them.
                    hold.Close();
                    IEncodeSession stillNone;
                    EncodeOutcome stillBusy = encoder.Begin(foreign, Cut(clock, 30), CancellationToken.None,
                        out stillNone);
                    Assert.Equal(EncodeStatus.Busy, stillBusy.Status);
                    Assert.Null(stillNone);
                    DecodeBackOutcome reserved = encoder.DecodeBack(ScratchTarget(roots, "exec-a", garbage), 1,
                        Cut(clock, 30), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Busy, reserved.Status);
                    Assert.Null(reserved.Binding);

                    //◇ The exact session takes its own late answer, and the reservation ends there: the same
                    //◇  unrelated verification is now answered on its own content instead of refused.
                    EncodeSlice acked = session.EncodeFor(TimeSpan.FromSeconds(120), Cut(clock, 30),
                        CancellationToken.None);
                    Assert.Equal(EncodeStatus.Started, acked.Status);
                    Assert.Equal(0, acked.FramesWritten);
                    DecodeBackOutcome answered = encoder.DecodeBack(ScratchTarget(roots, "exec-a", garbage), 1,
                        Cut(clock, 30), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Undecodable, answered.Status);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(garbageBytes), answered.Binding.Sha256);

                    //◇ That session then continues to its own finalized output, which is what frees this owner.
                    Assert.True(session.EncodeFor(TimeSpan.FromSeconds(120), Cut(clock, 30),
                        CancellationToken.None).AllFramesWritten);
                    Assert.Equal(EncodeStatus.Finalized,
                        session.Finalize(Cut(clock, 30), CancellationToken.None).Status);
                    Assert.Equal(1, roots.OwnedDecoder().Decode(job.ScratchLocator, 3).Frames.Count);

                    //◇ Only now is the other job admitted, and it progresses to a real output of its own.
                    IEncodeSession second;
                    Assert.Equal(EncodeStatus.Started,
                        encoder.Begin(foreign, Cut(clock, 30), CancellationToken.None, out second).Status);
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

        //◆ Native return alone is insufficient: callbacks, Media Foundation teardown and the actual thread join must
        //◆ finish.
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
                    MediaFoundationEncoder encoder = roots.OwnedEncoder(clock, jpeg);
                    string framePath;
                    EncodeJob job = HeldFrameJob(roots, "job-1", "attempt-1", out framePath);
                    EncodeJob foreign = HeldFrameJob(roots, "job-2", "attempt-2", out framePath);
                    IEncodeSession session;
                    Assert.Equal(EncodeStatus.Started,
                        encoder.Begin(job, Cut(clock, 30), CancellationToken.None, out session).Status);

                    //◇ Both callers' cuts are stamped here, before anything is advanced, so ending them is this
                    //◇  case's own act and never a race with either caller's own start.
                    MonotonicCut retireCut = Cut(clock, 30);
                    var owed = new EncoderRetirement[1];
                    Thread retiring = null;
                    hold = FileOpenOplock.Open(framePath);
                    EncodeSlice unfinished = HeldSliceAtFileEntry(roots, clock, session, Cut(clock, 30), hold,
                        "the held slice's caller", () =>
                        {
                            //◇ Retirement is asked WHILE that call is acting at the file, from its own owned
                            //◇  thread, because the asking thread waits inside this owner.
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

                    //◆ An acting native call is not retired by asking: the answer is Owed and it names the
                    //◆  exact job still acting, so no closing flag or ended cut stands in for the join.
                    Assert.Equal(EncoderRetirementStatus.Owed, owed[0].Status);
                    Assert.Same(job, owed[0].Acting);

                    //◇ That request did close admission, so nothing new enters while the owner is owed.
                    IEncodeSession none;
                    Assert.Equal(EncodeStatus.Busy,
                        encoder.Begin(foreign, Cut(clock, 30), CancellationToken.None, out none).Status);
                    Assert.Null(none);
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(foreign.ScratchLocator));

                    //◆ Only the actual end of that call, this owner's own platform teardown and the join of its
                    //◆  one thread answer Retired - and then the admitted owner is closed for good.
                    hold.Close();
                    EncoderRetirement retired = encoder.Retire(Cut(clock, 30), CancellationToken.None);
                    Assert.Equal(EncoderRetirementStatus.Retired, retired.Status);
                    Assert.Null(retired.Acting);
                    EncoderRetirement settled = encoder.Retire(Cut(clock, 30), CancellationToken.None);
                    Assert.Equal(EncoderRetirementStatus.Retired, settled.Status);
                    Assert.Null(settled.Acting);

                    //◇ Nothing was ever read on that course, and its own partial file stays for a later removal.
                    Assert.Empty(jpeg.Calls());
                    Assert.True(OwnedEncoderRootsSetup.FilePresent(job.ScratchLocator));

                    //◇ A retired owner admits nothing more, so the healthy follow-up belongs to a fresh owner
                    //◇  of these same roots, which encodes that same frame to a real finalized output.
                    MediaFoundationEncoder next = roots.OwnedEncoder(clock, new FramingRulesSubstitute());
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

        //◆ No unused startup or context is fabricated; the admitted owner closes once.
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
                    MediaFoundationEncoder encoder = roots.OwnedEncoder(clock, jpeg);

                    //◇ An owner that was never used has no thread to join and no platform context to shut
                    //◇  down, so Retired is established rather than waited for, and nothing is Owed.
                    EncoderRetirement first = encoder.Retire(Cut(clock), CancellationToken.None);
                    Assert.Equal(EncoderRetirementStatus.Retired, first.Status);
                    Assert.Null(first.Acting);

                    //◇ The admitted owner closes once: a second retirement neither re-runs a teardown nor degrades.
                    EncoderRetirement again = encoder.Retire(Cut(clock), CancellationToken.None);
                    Assert.Equal(EncoderRetirementStatus.Retired, again.Status);
                    Assert.Null(again.Acting);

                    //◇ Later native work is refused. The locator is correctly scoped but was never written, so
                    //◇  an owner that actually opened it would have answered Unavailable WITH a binding; Busy with
                    //◇  no binding at all is therefore an observation that no file was read and nothing submitted.
                    string absent = roots.ScratchLocator("never-written.mp4");
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(absent));
                    var target = new VideoDecodeTarget(new ExecutionBinding(roots.SourceRoot, "exec-1", "act-1"),
                        "job-1", "attempt-1", VideoFileLocation.Scratch, absent);
                    DecodeBackOutcome refusedWork = encoder.DecodeBack(target, 4, Cut(clock), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Busy, refusedWork.Status);
                    Assert.Null(refusedWork.Binding);
                    Assert.Equal(0, refusedWork.DecodedFrames);
                    Assert.Null(refusedWork.NativeCall);
                    Assert.False(refusedWork.NativeHResult.HasValue);
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(absent));

                    //◇ Caller storage operations stay separate from native retirement: a retired owner still
                    //◇  removes its own scratch residue and still tells a removal from an established absence.
                    string residue = roots.WriteOwnedFile(roots.ScratchLocator("residue.mp4"), new byte[] { 7, 7, 7 });
                    Assert.Equal(CleanupOutcome.Removed, encoder.RemoveScratch(residue, Cut(clock), CancellationToken.None));
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(residue));
                    Assert.Equal(CleanupOutcome.AlreadyAbsent, encoder.RemoveScratch(residue, Cut(clock), CancellationToken.None));

                    //◇ And a retired owner still prepares its configured scratch root, which submits no native work.
                    string later = Path.Combine(roots.Scratch, "later-leaf");
                    MediaFoundationEncoder provider = roots.OwnedEncoder(clock, jpeg, later);
                    Assert.Equal(EncoderRetirementStatus.Retired, provider.Retire(Cut(clock), CancellationToken.None).Status);
                    provider.PrepareScratchRoot(Cut(clock), CancellationToken.None);
                    Assert.True(OwnedEncoderRootsSetup.DirectoryPresent(later));

                    //◇ No framing rule was consulted on any of these paths, so no frame was read or decoded.
                    Assert.Empty(jpeg.Calls());
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◆ Observe actual files and a foreign sentinel; removal scope is exact and cannot escape the owned scratch
        //◆ root.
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
                    MediaFoundationEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    VideoSpecification video = EncodeJobsTestData.ProductVideo();
                    CaptureTerms capture = EncodeJobsTestData.ProductCapture();

                    const string FrameName = "frames/frame-000000000001.jpg";
                    byte[] frameBytes = roots.WriteOwnedJpeg(roots.InExecution("exec-a", FrameName), 64, 48,
                        Color.FromArgb(0x1A, 0x8A, 0xCA), Color.FromArgb(0xCA, 0x3A, 0x1A));
                    WindowFact window = EncodeJobsTestData.Window("w1", "exec-a", 0L, 2500000L,
                        EncodeJobsTestData.Frame(0L, FrameName, frameBytes.Length,
                            OwnedEncoderRootsSetup.Digest(frameBytes)));
                    Assert.Equal(1, EncodeTimeline.Represented(ImmutableArray.Create(window)).Length);

                    //◇ A neighbour inside the scratch root and a sentinel outside it, both this case's own
                    //◇  files, plus a traversing locator that resolves onto that very sentinel. The sentinel
                    //◇  really exists, so a removal that escaped the root would actually destroy something.
                    var neighbourBytes = new byte[] { 1, 2, 3, 4 };
                    string neighbour = roots.WriteOwnedFile(roots.ScratchLocator("neighbour.mp4"), neighbourBytes);
                    var sentinelBytes = new byte[] { 9, 9, 9 };
                    string sentinel = roots.WriteOwnedFile(roots.UncreatedUnderOwned("sentinel"), sentinelBytes);
                    string escaping = Path.Combine(roots.Scratch, "..", Path.GetFileName(sentinel));
                    Assert.Equal(sentinel, Path.GetFullPath(escaping));

                    string scratch = roots.ScratchLocator("attempt-1.mp4");
                    IEncodeSession session;
                    Assert.Equal(EncodeStatus.Started, encoder.Begin(
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1", "attempt-1",
                            scratch, video, capture, window),
                        Cut(time, 120), CancellationToken.None, out session).Status);
                    Assert.True(OwnedEncoderRootsSetup.FilePresent(scratch));

                    //◇ While that session is live its own file is NOT removable, and it stays on disk: the
                    //◇  Removed below is therefore attributable to the ended session and not to this guard
                    //◇  being absent.
                    Assert.Equal(CleanupOutcome.Remaining,
                        encoder.RemoveScratch(scratch, Cut(time, 120), CancellationToken.None));
                    Assert.True(OwnedEncoderRootsSetup.FilePresent(scratch));

                    //◇ Its own terminal answer leaves exactly its own partial file behind for later removal,
                    //◇  and touches neither the neighbour inside the root nor the sentinel outside it.
                    EncodeOutcome ended = session.Abandon(Cut(time, 120), CancellationToken.None);
                    Assert.Equal(EncodeStatus.Abandoned, ended.Status);
                    Assert.Equal(scratch, ended.ScratchLocator);
                    Assert.True(OwnedEncoderRootsSetup.FilePresent(scratch));
                    Assert.Equal(neighbourBytes, File.ReadAllBytes(neighbour));
                    Assert.Equal(sentinelBytes, File.ReadAllBytes(sentinel));

                    //◇ Removal scope is the configured scratch root and nothing else: a path outside it, a
                    //◇  traversing spelling that resolves outside it, and the root itself are all Remaining,
                    //◇  and every one of those files and directories is still exactly as it was.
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

                        //◇ The next job must finalize while removal of the first scratch is still denied.
                        string second = roots.ScratchLocator("attempt-2.mp4");
                        IEncodeSession next;
                        Assert.Equal(EncodeStatus.Started, encoder.Begin(
                            EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-2", "attempt-2",
                                second, video, capture, window),
                            Cut(time, 120), CancellationToken.None, out next).Status);
                        Assert.True(next.EncodeFor(TimeSpan.FromSeconds(90), Cut(time, 120),
                            CancellationToken.None).AllFramesWritten);
                        Assert.Equal(EncodeStatus.Finalized,
                            next.Finalize(Cut(time, 120), CancellationToken.None).Status);
                        Assert.Equal(1, roots.OwnedDecoder().Decode(second, 3).Frames.Count);
                        Assert.Equal(neighbourBytes, File.ReadAllBytes(neighbour));
                        Assert.Equal(sentinelBytes, File.ReadAllBytes(sentinel));
                        Assert.True(OwnedEncoderRootsSetup.FilePresent(scratch));
                    }

                    //◇ Its own abandoned partial is removed, exactly once; a second call tells that
                    //◇  established absence from a removal, and the neighbour is still untouched.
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

        //◆ Missing ancestors are not recursively created; expired or withdrawn setup starts no new I/O.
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

                    //◇ Its own leaf, whose parent actually exists, is the one directory a nonrecursive
                    //◇  creation can make.
                    string leaf = roots.UncreatedUnderOwned("leaf");
                    MediaFoundationEncoder provider = roots.OwnedEncoder(clock, jpeg, leaf);
                    Assert.False(OwnedEncoderRootsSetup.DirectoryPresent(leaf));
                    provider.PrepareScratchRoot(Cut(clock), CancellationToken.None);
                    Assert.True(OwnedEncoderRootsSetup.DirectoryPresent(leaf));

                    //◇ An absent ancestor is not created, and neither is the leaf beneath it.
                    string absentParent = roots.UncreatedUnderOwned("absent");
                    string deep = Path.Combine(absentParent, "leaf");
                    MediaFoundationEncoder nonrecursive = roots.OwnedEncoder(clock, jpeg, deep);
                    nonrecursive.PrepareScratchRoot(Cut(clock), CancellationToken.None);
                    Assert.False(OwnedEncoderRootsSetup.DirectoryPresent(absentParent));
                    Assert.False(OwnedEncoderRootsSetup.DirectoryPresent(deep));
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(deep));

                    //◇ The original cut, ended by advancing the case's own clock past its bound, starts no I/O.
                    string afterCut = roots.UncreatedUnderOwned("expired");
                    MediaFoundationEncoder expired = roots.OwnedEncoder(clock, jpeg, afterCut);
                    MonotonicCut original = Cut(clock);
                    clock.Advance(TimeSpan.FromSeconds(5));
                    expired.PrepareScratchRoot(original, CancellationToken.None);
                    Assert.False(OwnedEncoderRootsSetup.DirectoryPresent(afterCut));

                    //◇ A withdrawn caller is distinct from an expired cut and also starts no I/O.
                    string afterWithdrawal = roots.UncreatedUnderOwned("withdrawn");
                    MediaFoundationEncoder withdrawn = roots.OwnedEncoder(clock, jpeg, afterWithdrawal);
                    using (var cancelled = new CancellationTokenSource())
                    {
                        cancelled.Cancel();
                        withdrawn.PrepareScratchRoot(Cut(clock), cancelled.Token);
                    }
                    Assert.False(OwnedEncoderRootsSetup.DirectoryPresent(afterWithdrawal));

                    //◇ A fresh cut on the same refused owner still provides the leaf, so the two refusals above
                    //◇  are attributable to the ended cut and the absent ancestor, not to a spent owner.
                    withdrawn.PrepareScratchRoot(Cut(clock), CancellationToken.None);
                    Assert.True(OwnedEncoderRootsSetup.DirectoryPresent(afterWithdrawal));

                    //◇ Scratch-root preparation submits no Media Foundation work and consults no framing rule,
                    //◇  so each owner retires without any native context to tear down.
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

        //◆ A fresh later owned call may retry root provision; no prior obstacle is silently deleted.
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

                    //◇ A case-owned file occupies the exact scratch-root name the owner would create.
                    string leaf = roots.UncreatedUnderOwned("obstacle");
                    var obstacle = new byte[] { 1, 2, 3, 4, 5 };
                    roots.WriteOwnedFile(leaf, obstacle);
                    MediaFoundationEncoder encoder = roots.OwnedEncoder(clock, jpeg, leaf);

                    encoder.PrepareScratchRoot(Cut(clock), CancellationToken.None);

                    //◇ The obstacle is neither removed nor replaced by a directory: its exact bytes remain.
                    Assert.True(OwnedEncoderRootsSetup.FilePresent(leaf));
                    Assert.False(OwnedEncoderRootsSetup.DirectoryPresent(leaf));
                    Assert.Equal(obstacle, File.ReadAllBytes(leaf));

                    //◇ An already present root keeps everything inside it; preparation is not a clearing step.
                    string populated = roots.UncreatedUnderOwned("populated");
                    var kept = new byte[] { 9, 8 };
                    string keptFile = roots.WriteOwnedFile(Path.Combine(populated, "kept.bin"), kept);
                    MediaFoundationEncoder second = roots.OwnedEncoder(clock, jpeg, populated);
                    second.PrepareScratchRoot(Cut(clock), CancellationToken.None);
                    Assert.True(OwnedEncoderRootsSetup.DirectoryPresent(populated));
                    Assert.True(OwnedEncoderRootsSetup.FilePresent(keptFile));
                    Assert.Equal(kept, File.ReadAllBytes(keptFile));

                    //◇ The case, never the subject, clears the obstacle; a fresh later owned call then provides
                    //◇  the eligible leaf, so the preservation above was not a permanently spent owner.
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

        //◆ No ambient current-directory interpretation or process-wide CWD mutation can change path authority.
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
                    //◇ A fresh stem, so every ambient resolution below names something that certainly does
                    //◇  not exist.
                    string stem = "mega-enc-amb-" + Guid.NewGuid().ToString("N").Substring(0, 12);
                    //◇ The system directory's drive is always a real local volume, whatever TEMP is on.
                    string drive = Path.GetPathRoot(Environment.SystemDirectory).Substring(0, 2);

                    //◆ This case never reads or writes Environment.CurrentDirectory: a process-wide current
                    //◆  directory is shared state, and authority must not depend on it in either direction.
                    string[] refusedNames = { drive + stem, "\\" + stem, stem };
                    foreach (string refused in refusedNames)
                    {
                        //◇ What the ambient current directory would resolve the name to, computed by the case.
                        string ambient = Path.GetFullPath(refused);
                        Assert.False(OwnedEncoderRootsSetup.DirectoryPresent(ambient));
                        Assert.False(OwnedEncoderRootsSetup.FilePresent(ambient));
                        MediaFoundationEncoder encoder = roots.OwnedEncoder(clock, jpeg, refused);
                        encoder.PrepareScratchRoot(Cut(clock), CancellationToken.None);
                        Assert.False(OwnedEncoderRootsSetup.DirectoryPresent(ambient));
                        Assert.False(OwnedEncoderRootsSetup.FilePresent(ambient));
                        Assert.Equal(EncoderRetirementStatus.Retired, encoder.Retire(Cut(clock), CancellationToken.None).Status);
                    }

                    //◇ The same stem as a full path under the owned root is provided under the very same
                    //◇  unchanged current directory, so each refusal above is attributable to the name's form alone.
                    string absolute = Path.Combine(roots.Owned, stem);
                    MediaFoundationEncoder admitted = roots.OwnedEncoder(clock, jpeg, absolute);
                    admitted.PrepareScratchRoot(Cut(clock), CancellationToken.None);
                    Assert.True(OwnedEncoderRootsSetup.DirectoryPresent(absolute));

                    Assert.Empty(jpeg.Calls());
                    Assert.Equal(EncoderRetirementStatus.Retired, admitted.Retire(Cut(clock), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◆ Retain default/lower/non-divisor/held-out profile observations without inventing a universal provider rule.
        //◆ Each row below is this host's own recorded output for one declared frame rate, and nothing here
        //◆  generalizes them: no rule is derived across rates, and the model agreement this unit asserts
        //◆  elsewhere stays at the product profile, which is the one a published output is qualified at.
        //◆ The container timescale each rate resolves to is read from the recorded rows themselves - a
        //◆  quarter second is 7500 units at thirty frames a second and 250 at one - never assumed.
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
                    MediaFoundationEncoder encoder = roots.OwnedEncoder(time, jpeg);
                    //◇ The product geometry and bounds at two other declared rates, so the only thing that
                    //◇  differs from the product rows is the rate itself.
                    VideoSpecification product = EncodeJobsTestData.ProductVideo();
                    var nondivisor = new VideoSpecification(product.Width, product.Height, 30,
                        product.TargetBitsPerSecond, product.MaxVideoBytes);
                    var heldOut = new VideoSpecification(product.Width, product.Height, 1,
                        product.TargetBitsPerSecond, product.MaxVideoBytes);

                    //◇ A non-divisor rate: the product cadence is seven and a half frames at thirty a
                    //◇  second, so every submitted jitter lands between two frame boundaries.
                    ImmutableArray<TimelineInterval> thirtyLine;
                    DecodeBackOutcome thirty = EncodedSeries(roots, encoder, time, nondivisor, "exec-a",
                        "job-fps30", SinkObservationsTestData.Jitter(), out thirtyLine);
                    Assert.Equal(30000L, thirty.TimescaleHz);
                    AssertRecordedDurations(SinkObservationsTestData.Fps30JitterObserved, thirty,
                        "the jitter row at thirty frames a second");

                    //◇ A held-out rate below the cadence: a quarter second is a quarter of one frame, so the
                    //◇  quarter-unit row has nothing left to pay out at all.
                    ImmutableArray<TimelineInterval> quarterLine;
                    DecodeBackOutcome quarter = EncodedSeries(roots, encoder, time, heldOut, "exec-b",
                        "job-fps1-quarter", SinkObservationsTestData.Quarter, out quarterLine);
                    Assert.Equal(1000L, quarter.TimescaleHz);
                    AssertRecordedDurations(SinkObservationsTestData.Fps1QuarterObserved, quarter,
                        "the quarter-unit row at one frame a second");

                    //◇ And the same three hundred jittered durations at that held-out rate, where the whole
                    //◇  tenth of a millisecond is absorbed and the recorded row stays flat.
                    ImmutableArray<TimelineInterval> flatLine;
                    DecodeBackOutcome flat = EncodedSeries(roots, encoder, time, heldOut, "exec-c",
                        "job-fps1-jitter", SinkObservationsTestData.Jitter(), out flatLine);
                    Assert.Equal(1000L, flat.TimescaleHz);
                    AssertRecordedDurations(SinkObservationsTestData.Fps1JitterObserved, flat,
                        "the jitter row at one frame a second");

                    //◇ The same submitted row is answered differently at each rate, which is why none of
                    //◇  these observations is reported as a provider rule.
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

        //◆ Actual final-path authority admits only the selected output; competing writers/deleters remain denied until
        //◆ done.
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

                    //◇ One real published output, produced by an owner that is then retired, so the owner that
                    //◇  verifies it below has never opened a session and never went through an opening.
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
                    MediaFoundationEncoder producer = roots.OwnedEncoder(time, jpeg);
                    IEncodeSession session;
                    Assert.Equal(EncodeStatus.Started, producer.Begin(
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1", "attempt-1",
                            scratch, video, capture, window),
                        Cut(time, 120), CancellationToken.None, out session).Status);
                    Assert.True(session.EncodeFor(TimeSpan.FromSeconds(90), Cut(time, 120), CancellationToken.None).AllFramesWritten);
                    Assert.Equal(EncodeStatus.Finalized, session.Finalize(Cut(time, 120), CancellationToken.None).Status);
                    Assert.Equal(EncoderRetirementStatus.Retired, producer.Retire(Cut(time, 120), CancellationToken.None).Status);

                    //◇ The CASE publishes, because this component has no publication of its own.
                    const string PublishedName = "videos/out.mp4";
                    string published = roots.InExecution("exec-a", PublishedName);
                    Directory.CreateDirectory(Path.GetDirectoryName(published));
                    File.Copy(scratch, published);
                    byte[] publishedBytes = File.ReadAllBytes(published);

                    //◇ A FRESH owner that has never begun a session: verifying an already published output is
                    //◇  its only course, so it must acquire its own platform context and later join its own thread.
                    MediaFoundationEncoder fresh = roots.OwnedEncoder(time, new FramingRulesSubstitute());

                    //◇ The competing writer's probe permits existing READERS (FileShare.Read), so the probe's
                    //◇  own sharing mode can never be what refuses it and can never evict the subject's read.
                    //◇  A probe asking FileShare.None would conflict with any existing reader and so would be
                    //◇  refused even by a subject that permitted writers - it would pass a wrong implementation.
                    //◇ Only an actual sharing violation (Win32 32) is counted as a denial; any other failure
                    //◇  is counted separately and must be zero, so an unrelated refusal cannot satisfy the claim.
                    //◇ A concurrent writer may legitimately win the file before this owner's read is admitted
                    //◇  at all: Windows refuses a read open whose own share does not cover a held writer's
                    //◇  access, and that refusal is a true answer about the file rather than a defect. So what
                    //◇  this case owes is not "the read never loses" but "when the read IS admitted, a real
                    //◇  competing writer is denied during it" - and the apparatus below drives a legitimately
                    //◇  contended admission, then requires EVERYTHING of the one attempt that actually read.
                    //◇ ONE original cut covers every attempt; no attempt is given a fresh budget. At most
                    //◇  three attempts are made. Each stops and positively JOINS its own probe and clears every
                    //◇  counter before the next, so no earlier attempt's denial can ever be borrowed by the
                    //◇  attempt that succeeds. Only a settled SHARING refusal that established nothing - no
                    //◇  binding, no frame, the managed file operation named, Win32 32 - is a contender win
                    //◇  worth another attempt; any other answer is this case's own red and stops it at once.
                    //◇ This is test apparatus driving a contended read, NOT a production retry policy: the
                    //◇  owner itself retries nothing, and each attempt is one ordinary admitted call.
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

                        //◇ Every counter is cleared before this attempt, so whatever it reports is its own.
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
                                //◇ A contender that never lets go cannot be contended WITH. An unpaced spin
                                //◇  holds a write handle for most of wall time, so this owner's single open
                                //◇  lands on it almost always and no read is ever admitted - which is exactly
                                //◇  what the 107-allowed, 0-denied diagnostic observed. Pausing between
                                //◇  attempts makes the contention real rather than total, and still leaves
                                //◇  many attempts inside one admitted read, every one of which must be denied.
                                Thread.Sleep(1);
                            }
                        });
                        competitor.IsBackground = true;
                        competitor.Start();
                        //◇ Owned the moment it is running, so a thread that does not join is reported
                        //◇  beside the primary rather than ignored.
                        roots.OwnedThread(competitor, "published write probe, attempt " + attempt);

                        DecodeBackOutcome answer = fresh.DecodeBack(target, represented.Length, contended, CancellationToken.None);

                        //◇ Stopped AND positively joined before any counter of this attempt is read, so the
                        //◇  numbers are this attempt's own and this case's own later baseline open can never
                        //◇  be the handle that refused a straggling probe.
                        Volatile.Write(ref probing, 0);
                        Assert.True(competitor.Join(TimeSpan.FromSeconds(30)),
                            "the competing writer thread of attempt " + attempt + " did not join, so its "
                            + "attempts cannot be attributed");

                        if (answer.Status == DecodeBackStatus.Decoded) { verified = answer; break; }

                        //◇ The only answer another attempt is permitted after: a settled sharing refusal
                        //◇  that established nothing at all. Any other status, a retained binding, a counted
                        //◇  frame, an unnamed operation or any HResult but Win32 32 is this case's own red,
                        //◇  never an unknown to be retried.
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

                    //◇ Writable again once every probe has stopped, which together with each attempt's own
                    //◇  baseline makes the denials during the admitted read attributable to that read.
                    Assert.True(WritableNow(published), "the published file was not writable after the hold ended");

                    //◇ One attempt actually read the file. Nothing here accepts an unread answer: three
                    //◇  settled contender wins and no admitted read leaves the claim unestablished, which is
                    //◇  this case's own red.
                    Assert.True(verified != null, "none of " + attemptsMade + " attempt(s) was admitted to read "
                        + "the published output - every one was refused by sharing before the read began - so "
                        + "this owner's held-read write denial is unestablished rather than disproved");

                    //◇ One stable read: the digest and the native decode answered on exactly the bytes this
                    //◇  case published, and those bytes are unchanged afterwards. The target stays strict -
                    //◇  Decoded, nothing else accepted, no Either/Or - and the message surfaces this owner's
                    //◇  own typed answer beside this attempt's own counters.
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

                    //◇ A competing writer was actually refused BY SHARING while THAT read was in progress,
                    //◇  and nothing else refused it. The counters were cleared before that attempt, so every
                    //◇  denial counted here happened while this owner held the file and no earlier attempt's
                    //◇  refusal is carried into it. This establishes write denial only: no deletion was
                    //◇  attempted, so this case claims nothing about delete protection.
                    Assert.Equal(0, unattributed);
                    Assert.True(denied > 0, "the admitted read was not observed to deny any competing write "
                        + "attempt (" + allowed + " were allowed during it), so the held read's write denial is "
                        + "unestablished rather than disproved");

                    //◇ The same relative name under ANOTHER execution is not this output: final-path authority
                    //◇  admits only the selected one, and no binding at all is established for the other.
                    var foreign = new VideoDecodeTarget(new ExecutionBinding(roots.SourceRoot, "exec-b", "act-1"),
                        "job-1", "attempt-1", VideoFileLocation.PublishedOutput, PublishedName);
                    DecodeBackOutcome elsewhere = fresh.DecodeBack(foreign, represented.Length, Cut(time, 120), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Unavailable, elsewhere.Status);
                    Assert.Null(elsewhere.Binding);

                    //◇ The fresh owner's own context and thread are ended by its own retirement.
                    Assert.Equal(EncoderRetirementStatus.Retired, fresh.Retire(Cut(time, 120), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                //◇ The probe is stopped on EVERY path before cleanup, and the thread itself is joined by the
                //◇  owned boundary, which reports an unjoined thread beside the primary rather than over it.
                Volatile.Write(ref probing, 0);
                roots.Settle(primary);
            }
        }

        //◆ A deterministic, single-threaded confirmation of the exact Windows CreateFile physics the
        //◆  published-read case above depends on, authored to diagnose its one observed FAIL rather than to
        //◆  invent a cause for it: an existing (FileAccess.Write, FileShare.Read) handle denies a SUBSEQUENT
        //◆  (FileAccess.Read, FileShare.Read) open with a genuine sharing violation, even though the existing
        //◆  handle's own share mode explicitly permits readers. CreateFile's compatibility check is
        //◆  bidirectional: the new open's OWN requested share mode must also cover the already-open handle's
        //◆  access, and a share of Read does not cover an existing Write. No production code and no Media
        //◆  Foundation are reached here; this establishes only the physical premise. It does not establish,
        //◆  and does not claim to establish, that this premise is the actual cause of the observed FAIL.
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

                    //◇ Writable before anything holds it, the same baseline check the case above uses.
                    Assert.True(WritableNow(path));

                    using (File.Open(path, FileMode.Open, FileAccess.Write, FileShare.Read))
                    {
                        //◇ This read open requests ONLY Share.Read for ITSELF. Per the bidirectional
                        //◇  check, that does not offer write-sharing back to the already-open writer above,
                        //◇  so it is refused - the exact asymmetry the published-read case's write probe can
                        //◇  hit against the subject's own first read open.
                        IOException denied = Assert.Throws<IOException>(() =>
                            File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read).Dispose());
                        Assert.Equal(32, denied.HResult & 0xFFFF);
                    }

                    //◇ The positive control: the SAME read open succeeds once the writer's handle is
                    //◇  actually closed, so the refusal above is attributable to that hold and nothing else.
                    File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read).Dispose();
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◆ The production read admission itself, under a writer that is really held rather than raced for.
        //◆  This owner opens the named file denying write and delete, so while another writer holds it this
        //◆  owner's own open is refused - and that refusal must arrive as a SETTLED unavailability that says
        //◆  exactly what happened: the managed file operation that did not complete, carrying that operation's
        //◆  own sharing HResult, with no binding and no counted frame, because nothing was read.
        //◆ Then the SAME owner, once that writer has closed, must read the same file healthily to its exact
        //◆  binding and count - so the refusal is shown to have established nothing, retained nothing and
        //◆  poisoned no later read on that owner.
        //◆ This is the positive premise the contended published case rests on, produced deterministically:
        //◆  the writer is held across the whole refused call, so no timing is relied upon.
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

                    //◇ One real produced output, by an owner that is then retired.
                    string scratch = roots.ScratchLocator("attempt-1.mp4");
                    MediaFoundationEncoder producer = roots.OwnedEncoder(time, new FramingRulesSubstitute());
                    IEncodeSession session;
                    Assert.Equal(EncodeStatus.Started, producer.Begin(
                        EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1", "attempt-1",
                            scratch, video, capture, window),
                        Cut(time, 120), CancellationToken.None, out session).Status);
                    Assert.True(session.EncodeFor(TimeSpan.FromSeconds(90), Cut(time, 120), CancellationToken.None).AllFramesWritten);
                    Assert.Equal(EncodeStatus.Finalized, session.Finalize(Cut(time, 120), CancellationToken.None).Status);
                    Assert.Equal(EncoderRetirementStatus.Retired, producer.Retire(Cut(time, 120), CancellationToken.None).Status);

                    //◇ The CASE publishes, because this component has no publication of its own.
                    const string PublishedName = "videos/out.mp4";
                    string published = roots.InExecution("exec-a", PublishedName);
                    Directory.CreateDirectory(Path.GetDirectoryName(published));
                    File.Copy(scratch, published);
                    byte[] publishedBytes = File.ReadAllBytes(published);

                    MediaFoundationEncoder fresh = roots.OwnedEncoder(time, new FramingRulesSubstitute());
                    var target = new VideoDecodeTarget(new ExecutionBinding(roots.SourceRoot, "exec-a", "act-1"),
                        "job-1", "attempt-1", VideoFileLocation.PublishedOutput, PublishedName);

                    //◇ A real writer HOLDS the published output across the whole refused call.
                    DecodeBackOutcome refused;
                    using (File.Open(published, FileMode.Open, FileAccess.Write, FileShare.Read))
                    {
                        refused = fresh.DecodeBack(target, represented.Length, Cut(time, 120), CancellationToken.None);
                    }

                    //◇ A settled unavailability that names its own cause: nothing was read, so there is no
                    //◇  binding and no frame; and the cause is this owner's own file operation with the
                    //◇  sharing HResult Windows actually returned, never a Media Foundation call.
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

                    //◇ The SAME owner, once that writer has closed: a healthy read to its exact binding and
                    //◇  count, so the refusal retained nothing and left no custody behind it.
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

                    //◇ The fresh owner's own context and thread are ended by its own retirement.
                    Assert.Equal(EncoderRetirementStatus.Retired, fresh.Retire(Cut(time, 120), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◆ One held read binds hashing, container parsing and native counting to ONE content: for its whole
        //◆  duration this owner's own open denies write AND delete, so a competing removal or replacement
        //◆  cannot make hashing observe one file and decoding observe another. Once the answer is returned the
        //◆  same operations are permitted, and a replacement then changes what a later read establishes - which
        //◆  is what makes the denial above a guarantee about the answer rather than about the filesystem.
        //◆ This is the physical claim declared at this unit's accepted-job Protocol as
        //◆  EncodingAttemptUnitTest.VerifyExisting_HashParseAndDecodeShareOneWriteDeleteDeniedFile, moved to the
        //◆  owner that actually holds the file; that Protocol's own port-custody meaning stays in its own home.
        //◇ The contending operations hold NO handle of their own: each is attempted against this owner's
        //◇  live read and refused by it, so nothing here proves a product lock from a test-held lock.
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

                    //◇ One real three-sample candidate and one real single-sample replacement, so a
                    //◇  replacement that landed would be observable as a different digest AND a different
                    //◇  count. Both come from an owner that is then retired, so the owner that verifies below
                    //◇  has never opened a session.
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
                    MediaFoundationEncoder producer = roots.OwnedEncoder(time, new FramingRulesSubstitute());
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

                    //◇ The CASE publishes, because this component has no publication of its own.
                    const string PublishedName = "videos/out.mp4";
                    byte[] publishedBytes = Published(roots, "exec-a", PublishedName, candidateScratch);
                    string published = roots.InExecution("exec-a", PublishedName);
                    string movedAway = roots.InExecution("exec-a", "videos/taken-away.mp4");

                    //◇ The apparatus can really remove and really move in this very folder when nothing
                    //◇  holds the file, established on a sibling copy, so no denial below can be an access
                    //◇  rule that refuses these operations at all times.
                    string sibling = roots.InExecution("exec-a", "videos/sibling.mp4");
                    string siblingMoved = roots.InExecution("exec-a", "videos/sibling-moved.mp4");
                    File.Copy(published, sibling);
                    File.Move(sibling, siblingMoved);
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(sibling));
                    File.Delete(siblingMoved);
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(siblingMoved));

                    MediaFoundationEncoder fresh = roots.OwnedEncoder(time, new FramingRulesSubstitute());
                    VideoDecodeTarget target = PublishedTarget(roots, "exec-a", PublishedName);

                    //◇ ONE original cut covers every attempt; no attempt is given a fresh budget. At most
                    //◇  three are made, and each stops and positively JOINS its own probe and clears every
                    //◇  counter before the next, so no earlier attempt's denial can be borrowed by the one
                    //◇  that actually read. A contender here holds nothing, so the only way it can win is by
                    //◇  removing or moving the candidate outright - which destroys the arrangement and is the
                    //◇  one answer another attempt is permitted after, never an unknown to be retried.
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
                                //◇ A destructive attempt is made ONLY while this owner's hold is positively
                                //◇  observed, which this non-destructive detector establishes: a write open
                                //◇  is refused by sharing exactly while a reader that denies writers holds
                                //◇  the file, and succeeds when nobody does. Without it the very first
                                //◇  iteration would delete the candidate before the read even began, and
                                //◇  the case would measure its own apparatus instead of this owner's hold.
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
                                //◇ Paced, so the attempts are spread across the whole admitted read rather
                                //◇  than crowding its first instant.
                                Thread.Sleep(1);
                            }
                        });
                        competitor.IsBackground = true;
                        competitor.Start();
                        roots.OwnedThread(competitor, "published removal probe, attempt " + attempt);

                        DecodeBackOutcome answer = fresh.DecodeBack(target, represented.Length, contended,
                            CancellationToken.None);

                        //◇ Stopped AND positively joined before any counter of this attempt is read, so the
                        //◇  numbers are this attempt's own and nothing after the answer is counted into them.
                        Volatile.Write(ref probing, 0);
                        Assert.True(competitor.Join(TimeSpan.FromSeconds(30)), "the removal probe of attempt "
                            + attempt + " did not join, so its attempts cannot be attributed");

                        int lost = Volatile.Read(ref deleteAllowed) + Volatile.Read(ref moveAllowed);
                        if (answer.Status == DecodeBackStatus.Decoded && lost == 0) { verified = answer; break; }

                        //◇ Exactly two answers permit another attempt. Either the detector's own momentary
                        //◇  write handle refused this owner's open before it read anything - a settled
                        //◇  sharing refusal that established nothing - or a destructive attempt actually won
                        //◇  the file at the end of a hold, which takes the candidate away. Any other answer
                        //◇  is this case's own red and stops it at once, never an unknown to be retried.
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

                    //◇ One attempt actually read the file. Three lost candidates and no admitted read leaves
                    //◇  the claim unestablished rather than disproved, which is this case's own red.
                    Assert.True(verified != null, "none of " + attemptsMade + " attempt(s) was admitted to "
                        + "read the published output with the candidate intact, so this owner's held-read "
                        + "removal denial is unestablished rather than disproved");

                    //◇ Every removal and every move attempted while that read was admitted was refused BY
                    //◇  SHARING, and nothing else refused them: the counters were cleared before that attempt,
                    //◇  so each denial counted here happened while this owner held the file.
                    Assert.Equal(0, unattributed);
                    Assert.Equal(0, deleteAllowed);
                    Assert.Equal(0, moveAllowed);
                    Assert.True(deleteDenied > 0, "the admitted read denied no removal attempt, so delete "
                        + "denial is unestablished rather than disproved");
                    Assert.True(moveDenied > 0, "the admitted read denied no move attempt, so replacement "
                        + "denial is unestablished rather than disproved");

                    //◇ And the one answer it did establish is about the candidate's own bytes, whole: the
                    //◇  length and digest this case recomputed, and the sample count the candidate holds. So
                    //◇  hashing, parsing and counting all observed the one content that was never removed.
                    Assert.NotNull(verified.Binding);
                    Assert.Equal((long)publishedBytes.Length, verified.Binding.Length);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(publishedBytes), verified.Binding.Sha256);
                    Assert.Equal(represented.Length, verified.DecodedFrames);
                    Assert.Equal(represented.Length, verified.Samples.Length);
                    Assert.Equal(publishedBytes, File.ReadAllBytes(published));

                    //◇ Once that answer has been returned the very same operations are permitted: the file
                    //◇  moves away, so the denials above were this owner's hold and not an access rule.
                    File.Move(published, movedAway);
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(published));
                    Assert.Equal(publishedBytes, File.ReadAllBytes(movedAway));

                    //◇ A replacement may then take that exact name, and a later read of the same target
                    //◇  establishes the REPLACEMENT's digest and its own single sample. That is what the held
                    //◇  read prevented: this is the answer a landed replacement would have produced, so the
                    //◇  denial above protected the answer and not merely the file.
                    File.Copy(replacementScratch, published);
                    DecodeBackOutcome afterwards = fresh.DecodeBack(target, represented.Length, Cut(time, 120),
                        CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Decoded, afterwards.Status);
                    Assert.Equal(1, afterwards.DecodedFrames);
                    Assert.Equal(OwnedEncoderRootsSetup.Digest(replacementBytes), afterwards.Binding.Sha256);
                    Assert.NotEqual(verified.Binding.Sha256, afterwards.Binding.Sha256);

                    //◇ And the name can then be removed outright, which that read also denied.
                    File.Delete(published);
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(published));

                    Assert.Equal(EncoderRetirementStatus.Retired,
                        fresh.Retire(Cut(time, 120), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                //◇ The probe is stopped on EVERY path before cleanup, and the thread itself is joined by the
                //◇  owned boundary, which reports an unjoined thread beside the primary rather than over it.
                Volatile.Write(ref probing, 0);
                roots.Settle(primary);
            }
        }

        //◆ An absent frozen specification or capture term is an absent input, answered by this owner's declared
        //◆ pre-native refusal with the original cut still taking precedence; neither is dereferenced to decide it.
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
                    MediaFoundationEncoder encoder = roots.OwnedEncoder(clock, jpeg);
                    string scratch = roots.ScratchLocator("attempt-1.mp4");
                    WindowFact window = EncodeJobsTestData.Window("w1", "exec-a", 0, 1000,
                        EncodeJobsTestData.Frame(100, "frames/frame-000000000001.jpg", 10, "ab"));

                    //◇ Every other thing this owner establishes before the specification is well formed here,
                    //◇  so only the absent specification can account for the refusal.
                    EncodeJob missing = EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1",
                        "attempt-1", scratch, null, EncodeJobsTestData.ProductCapture(), window);
                    IEncodeSession session;
                    EncodeOutcome refused = encoder.Begin(missing, Cut(clock), CancellationToken.None, out session);
                    Assert.Equal(EncodeStatus.Failed, refused.Status);
                    Assert.Null(session);
                    Assert.Equal(scratch, refused.ScratchLocator);
                    Assert.NotNull(refused.Failure);
                    //◇ No native fact is invented for a call that was never submitted.
                    Assert.Null(refused.NativeCall);
                    Assert.False(refused.NativeHResult.HasValue);

                    //◇ Absent capture terms are the same family of absent input and also answer, not throw.
                    EncodeJob noCapture = EncodeJobsTestData.Job(roots.SourceRoot, "exec-a", "act-1", "job-1",
                        "attempt-1", scratch, EncodeJobsTestData.ProductVideo(), null, window);
                    EncodeOutcome withoutTerms = encoder.Begin(noCapture, Cut(clock), CancellationToken.None, out session);
                    Assert.Equal(EncodeStatus.Failed, withoutTerms.Status);
                    Assert.Null(session);

                    //◇ The original cut takes precedence over the refusal: an ended cut submitted nothing at all.
                    MonotonicCut original = Cut(clock);
                    clock.Advance(TimeSpan.FromSeconds(5));
                    EncodeOutcome expired = encoder.Begin(missing, original, CancellationToken.None, out session);
                    Assert.Equal(EncodeStatus.Expired, expired.Status);
                    Assert.Null(session);

                    //◇ No frame was read, no scratch file was created and no native context was needed.
                    Assert.Empty(jpeg.Calls());
                    Assert.False(OwnedEncoderRootsSetup.FilePresent(scratch));
                    Assert.Equal(EncoderRetirementStatus.Retired, encoder.Retire(Cut(clock), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◆ A published locator is execution-relative and is resolved only inside its own execution's folder, so
        //◆ one spelling names one execution's file; rooted, drive-relative, stream and traversing forms read
        //◆ nothing. Scope is enforced here; which candidate belongs to the job stays the caller's selection.
        [Fact]
        public void DecodeBack_PublishedLocatorIsExecutionRelativeAndCannotEscapeItsExecution()
        {
            using (var roots = new OwnedEncoderRootsSetup())
            {
                Exception primary = null;
                try
                {
                    //◇ This case lets the owner start its real native thread, so the owner is given the real
                    //◇  time provider: the arrangement's owned retirement is bounded by a cut stamped on this very
                    //◇  provider, and a manual clock nothing advances would leave that bound unreachable.
                    TimeProvider clock = TimeProvider.System;
                    var jpeg = new FramingRulesSubstitute();
                    MediaFoundationEncoder encoder = roots.OwnedEncoder(clock, jpeg);
                    const string Published = "videos/out.mp4";
                    //◇ Bytes whose first box length cannot fit the file, so the container is positively
                    //◇  contradicted by its own boxes and no native reader is reached.
                    var bytesA = new byte[16];
                    var bytesB = new byte[24];
                    for (int i = 0; i < bytesA.Length; i++) bytesA[i] = 0xFF;
                    for (int i = 0; i < bytesB.Length; i++) bytesB[i] = 0xFE;
                    string fileA = roots.WriteOwnedFile(roots.InExecution("exec-a", Published), bytesA);
                    string fileB = roots.WriteOwnedFile(roots.InExecution("exec-b", Published), bytesB);

                    //◇ The one relative spelling resolves under the TARGET's own execution, so it reads two
                    //◇  different files and reports each one's independently recomputed length and digest.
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

                    //◇ Each refused form answers with NO binding, which is the observation that no file was
                    //◇  opened: an actual read would have established one, as the two answers above did.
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

                    //◇ A scratch locator keeps its own absolute representation: the same relative spelling is
                    //◇  not one, so the two representations are never interchangeable.
                    var asScratch = new VideoDecodeTarget(new ExecutionBinding(roots.SourceRoot, "exec-a", "act-1"),
                        "job-1", "attempt-1", VideoFileLocation.Scratch, Published);
                    DecodeBackOutcome scratchRefused = encoder.DecodeBack(asScratch, 4, Cut(clock), CancellationToken.None);
                    Assert.Equal(DecodeBackStatus.Unavailable, scratchRefused.Status);
                    Assert.Null(scratchRefused.Binding);

                    //◇ Both actual files survive every refusal above with their exact bytes.
                    Assert.Equal(bytesA, File.ReadAllBytes(fileA));
                    Assert.Equal(bytesB, File.ReadAllBytes(fileB));
                    Assert.Empty(jpeg.Calls());
                    Assert.Equal(EncoderRetirementStatus.Retired, encoder.Retire(Cut(clock), CancellationToken.None).Status);
                }
                catch (Exception thrown) { primary = thrown; }
                roots.Settle(primary);
            }
        }

        //◆ Whether this exact file can be opened for writing right now with a probe that still permits
        //◆  readers. Used as the before-and-after baseline, so a refusal observed during a held read is
        //◆  attributable to that hold rather than to an access rule that refuses writers at all times.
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

        //◆ One accepted single-interval job of this execution whose own real frame file is returned, so a case
        //◆  can hold that exact file and have this owner's own read enter the hold. Each job id gets its own
        //◆  scratch locator; the frame is shared, because what a hold addresses is the read and not the picture.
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

        //◆ Leaves this owner's own frame read acting at a REAL held file past its caller's cut, and returns what
        //◆  that caller answered. The oplock holds the product's open inside CreateFile and WaitBreak is the
        //◆  positive witness that the open actually arrived; the caller runs on its own owned thread because the
        //◆  calling thread waits inside this owner, and the cut is ended by advancing this case's own clock.
        //◆ `whileActing` runs on the case's thread with the call still held, which is where an observation that
        //◆  must happen during the hold belongs. The hold stays open: its owner closes it on every path.
        private static EncodeSlice HeldSliceAtFileEntry(OwnedEncoderRootsSetup roots, ManualClock clock,
            IEncodeSession session, MonotonicCut callerCut, FileOpenOplock hold, string what, Action whileActing)
        {
            var answered = new EncodeSlice[1];
            var caller = new Thread(() =>
            {
                answered[0] = session.EncodeFor(TimeSpan.FromSeconds(120), callerCut, CancellationToken.None);
            });
            caller.IsBackground = true;
            Assert.False(hold.WaitBreak(TimeSpan.Zero), "another opener reached the held file before this caller");
            caller.Start();
            roots.OwnedThread(caller, what);
            Assert.True(hold.WaitBreak(TimeSpan.FromSeconds(30)), "this owner's own frame read never reached the "
                + "held file, so no real file boundary was entered for " + what);
            Assert.False(caller.Join(TimeSpan.Zero), "the caller ended before its held-boundary cut was advanced");
            if (whileActing != null) whileActing();
            clock.Advance(TimeSpan.FromSeconds(31));
            Assert.True(caller.Join(TimeSpan.FromSeconds(30)), what + " did not answer at its own cut");
            return answered[0];
        }

        //◆ One real encode of EXACTLY these submitted interval durations, finalized and then verified by this
        //◆  same owner, for a case whose oracle is a retained literal duration row.
        //◆ One accepted window carries the whole series: the first interval is requested time before any
        //◆  image and each later one is opened by its own frame's receipt, so the represented durations are the
        //◆  given ones - which this arrangement establishes element by element before anything is encoded.
        //◆ One real JPEG of the execution's own folder serves every interval, read again for each as
        //◆  production does, because what a timing row addresses is the sample cadence and not the picture.
        //◆ The slice is given a second per interval and its cut a further two minutes, so an ordinary host
        //◆  finishes the whole series and a pathologically slow one fails with its own written count rather
        //◆  than quietly verifying a shorter series.
        private static DecodeBackOutcome EncodedSeries(OwnedEncoderRootsSetup roots,
            MediaFoundationEncoder encoder, TimeProvider time, VideoSpecification video, string execution,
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
            IEncodeSession session;
            EncodeOutcome opened = encoder.Begin(EncodeJobsTestData.Job(roots.SourceRoot, execution, "act-1",
                jobId, "attempt-1", scratch, video, capture, window), Cut(time, budget),
                CancellationToken.None, out session);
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

        //◆ The retained row is the oracle: each sample's own duration element by element, and its presentation
        //◆  against this case's own chain from the literal origin ZERO, so no expected value comes from the subject.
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

        //◆ The type of the LAST top-level box of these bytes when the top-level boxes tile the whole file
        //◆  exactly, and null when they do not, so a layout a case cannot read is reported rather than assumed.
        //◆ A prerequisite reader only: four-character types with the 32-bit and 64-bit size forms, enough to
        //◆  step along the top level. It judges no answer - the subject's own answer stays the oracle.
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

        //◆ One whole file of a single top-level 'moov' box with exactly `bodyLength` zero body bytes: the
        //◆  smallest container shape that addresses this owner's metadata materialization ceiling and nothing
        //◆  else. Its body carries no track, so a materialized walk of it is a positive contradiction.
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

        //◆ One real produced output of the given job, driven to its own finalized terminal on the supplied
        //◆  owner, returned as the exact bytes a case may then recompute its own binding from. This is the
        //◆  ordinary admitted course only: a case that must observe an opening, a slice or an ending itself
        //◆  drives those calls in its own body and never through this.
        private static byte[] Produced(MediaFoundationEncoder encoder, TimeProvider time, EncodeJob job)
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

        //◆ The CASE's own publication of a produced output into that execution's own folder, because this
        //◆  component has no publication of its own; the published bytes are returned as read back from disk.
        private static byte[] Published(OwnedEncoderRootsSetup roots, string executionId, string relativePath,
            string producedFile)
        {
            string published = roots.InExecution(executionId, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(published));
            File.Copy(producedFile, published);
            return File.ReadAllBytes(published);
        }

        //◆ A scratch candidate of one execution: the absolute representation this Location requires.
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
