//◆ Declares owed real encode/decode, file authority, timing and physical owner-retirement cases.
//◆ Best-known arts: owner-local contract cases; independent observations; healthy progression.
//◇ Minimal sufficiency: explicit owed cases replace obsolete private arrangements, not their useful guarantees.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Drawing;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    public sealed class MediaFoundationEncoderUnitTest
    {
        //◆ One operation's own cut, stamped from the very provider the owner was given, at the moment the
        //◆  operation begins, exactly as composition would stamp it. Advancing a manual clock past the bound is how
        //◆  a case ends a cut; no case shortens a bound to simulate an expiry it did not actually reach.
        private static MonotonicCut Cut(TimeProvider time, double seconds = 5)
        {
            return new MonotonicCut(time.GetTimestamp(), TimeSpan.FromSeconds(seconds));
        }

        //◆ Use real Media Foundation; retain observed native-call/HRESULT, never infer a general frame-rate ceiling.
        [Fact]
        public void Begin_InitialConfiguredRepresentationRejected_PreservesActualCauseThenHealthyWorkProgresses()
        { throw new System.NotImplementedException(); }

        //◆ A case-owned file occupies the scratch leaf; remove that obstacle before the independent healthy request.
        [Fact]
        public void Begin_ManagedDirectoryFailureHasNoInventedNativeFactThenHealthyWorkProgresses()
        { throw new System.NotImplementedException(); }

        //◆ Use retained SinkObservations rows and real encode/decode; equal totals cannot replace per-sample checks.
        [Fact]
        public void Sink_UsesLiteralHalfUpAndRunningDriftObservations()
        { throw new System.NotImplementedException(); }

        //◆ Preserve the ShapedLag/ShapedAhead literal rows and their one-unit rejecting controls.
        [Fact]
        public void Sink_LastSampleKeepsPlainRoundingAtTheProductProfile()
        { throw new System.NotImplementedException(); }

        //◆ Use the retained fifteen-sample DisclosureObservations oracle and independent decoded-plane measurements.
        [Fact]
        public void Disclosures_AreVisibleOnIndependentlyDecodedNv12Samples()
        { throw new System.NotImplementedException(); }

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
        { throw new System.NotImplementedException(); }

        //◆ Exercise the actual file/session exclusion; an arbitrary requested count is not decode evidence.
        [Fact]
        public void DecodeBack_LiveSessionFileIsBusyAndExpectedCountIsNotTrusted()
        { throw new System.NotImplementedException(); }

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
        { throw new System.NotImplementedException(); }

        //◆ Frozen width/height/JPEG byte limits are real input bounds, not a fictional managed-memory reservation.
        [Fact]
        public void CaptureBounds_ExactLimitEncodesAndOneOverIsRefusedBeforeImageDecode()
        { throw new System.NotImplementedException(); }

        //◆ Actual case-owned foreign execution/path counterexamples cannot borrow source bytes or touch unrelated
        //◆ files.
        [Fact]
        public void Begin_ForeignFrameOrEscapingLocatorIsRefusedBeforeAnyFileOrDecode()
        { throw new System.NotImplementedException(); }

        //◆ Digest/length mismatch stays distinct from sharing or temporary I/O, and a healthy exact frame can progress.
        [Fact]
        public void EncodeFor_BadSourceBytesFailButUnavailableStorageOnlyDefersTheSlice()
        { throw new System.NotImplementedException(); }

        //◆ No invented decoding cause; actual teardown and subsequent different-job progress are both observed.
        [Fact]
        public void OpaqueImageDecodeFailureStaysUnavailableUntilActualCleanupAllowsHealthyWork()
        { throw new System.NotImplementedException(); }

        //◆ Observe profile/container and full decode under the same held input; never verify from a header or hash
        //◆ alone.
        [Fact]
        public void DecodeBack_TruncatedContainerIsNotAQualifiedCompleteOutput()
        { throw new System.NotImplementedException(); }

        //◆ A moov body over 1 MiB + 64 bytes per expected sample is Unavailable with its independently hashed binding.
        //◆ Expected count zero and a 1 MiB + 73-byte whole file cross that bound; a healthy decode must still follow.
        [Fact]
        public void DecodeBack_OverMetadataBoundIsUnavailableWithActualBindingThenHealthyWorkProgresses()
        { throw new System.NotImplementedException(); }

        //◆ Use a real entered boundary, preserve the original attempt, and release under an independent cleanup bound.
        [Fact]
        public void HeldNativeCall_OtherAttemptsStayBusyUntilExactSessionCanContinue()
        { throw new System.NotImplementedException(); }

        //◆ Native return alone is insufficient: callbacks, Media Foundation teardown and the actual thread join must
        //◆ finish.
        [Fact]
        public void Retire_ActingCallStaysOwedUntilActualOwnerThreadJoin()
        { throw new System.NotImplementedException(); }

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
        { throw new System.NotImplementedException(); }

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
        [Fact]
        public void Sink_NondivisorAndHeldOutRatesRetainExactSampleTiming()
        { throw new System.NotImplementedException(); }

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

        //◆ The cases below were authored for defects an independent source review reached at an earlier freeze,
        //◆  and for the approved locator-representation amendment. They narrow none of the declared identities
        //◆  above, which keep their own owed intent.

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

        private static VideoDecodeTarget PublishedTarget(OwnedEncoderRootsSetup roots, string executionId, string locator)
        {
            return new VideoDecodeTarget(new ExecutionBinding(roots.SourceRoot, executionId, "act-1"),
                "job-1", "attempt-1", VideoFileLocation.PublishedOutput, locator);
        }
    }
}
