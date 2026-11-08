//◆ Composes the immutable accepted job, window and frame facts an encoder case addresses.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    //◆ Every value here is written out by the case, never computed from the subject. The specification and
    //◆  capture terms are the frozen product profile of BuildVerification/evidence.settings.default, so a case that
    //◆  depends on a frozen bound depends on the actual one.
    //◇ SourceTick differs from ReceiptTick throughout, as in the timeline cases, so a body that read the
    //◇  source time instead of the receipt tick would be caught rather than silently accepted.
    //◇ Composition only: no file is written here, so a case that needs actual bytes asks the owned-roots
    //◇  arrangement for them and keeps its filesystem ownership in one place.
    internal static class EncodeJobsTestData
    {
        internal const string Domain = "mega-clock-encoder";

        //◆ The frozen product video profile: H.264 MP4 960 x 600 at 4 fps, 700,000 bits/second, 96 MiB cap.
        internal static VideoSpecification ProductVideo()
        {
            return new VideoSpecification(960, 600, 4, 700000, 100663296L);
        }

        //◆ The frozen product capture terms, including the 192 KiB individual JPEG bound and the
        //◆  1280 x 800 frame extent those bounds are declared against.
        internal static CaptureTerms ProductCapture()
        {
            return new CaptureTerms(TimeSpan.FromMilliseconds(250), 1280, 800, 70, 196608L,
                TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), 404, 8, 4096, 805306368L, 2097152L,
                TimeSpan.FromSeconds(1), 13);
        }

        internal static EncodeJob Job(StorageRoot sourceRoot, string executionId, string activationId,
            string jobId, string attemptId, string scratchLocator, VideoSpecification specification,
            CaptureTerms capture, params WindowFact[] windows)
        {
            return Job(sourceRoot, executionId, activationId, jobId, attemptId, scratchLocator, specification,
                capture, ImmutableArray<MissingExtent>.Empty, windows);
        }

        //◆ The same frozen job with its own authored ProcessVideoRequest.Losses, for a case that addresses
        //◆  that attempt-level loss array itself rather than a window's own Missing extents.
        internal static EncodeJob Job(StorageRoot sourceRoot, string executionId, string activationId,
            string jobId, string attemptId, string scratchLocator, VideoSpecification specification,
            CaptureTerms capture, ImmutableArray<MissingExtent> losses, params WindowFact[] windows)
        {
            var ids = new string[windows.Length];
            for (int i = 0; i < windows.Length; i++) ids[i] = windows[i].WindowId;
            return new EncodeJob(
                new ExecutionBinding(sourceRoot, executionId, activationId),
                new VideoJob(jobId, "profile-test", Domain, 0, 1000, ImmutableArray.Create(ids)),
                ImmutableArray.Create(windows), losses, specification, capture,
                attemptId, scratchLocator);
        }

        //◆ One accepted window of the named execution; its command names that execution, which is what the
        //◆  encoder checks before it reads anything.
        internal static WindowFact Window(string windowId, string executionId, long from, long to,
            params FrameReference[] frames)
        {
            return Window(windowId, executionId, from, to, ImmutableArray<MissingExtent>.Empty, frames);
        }

        //◆ The same accepted window carrying its own missing extents, which a case needs to address the
        //◆  disclosure a real extent raises; the frame-only overload above is this one with none.
        internal static WindowFact Window(string windowId, string executionId, long from, long to,
            ImmutableArray<MissingExtent> missing, params FrameReference[] frames)
        {
            return new WindowFact(windowId, new CommandReference(executionId, "admission-1", 1),
                TriggerClass.BlockingFailure,
                new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required,
                    TriggerClass.BlockingFailure),
                "profile-test", Point(from), Point(to), false, Point(from),
                ImmutableArray.Create(frames), missing);
        }

        //◆ One extent of established missing time inside a window, both bounds in this data's own clock domain.
        internal static MissingExtent Gap(long from, long to)
        {
            return new MissingExtent(Point(from), Point(to), "authored missing extent");
        }

        //◆ One accepted frame reference with its exact bound length and digest and its own execution-relative
        //◆  name; the file itself is written, when a case needs one, by the owned-roots arrangement.
        internal static FrameReference Frame(long receipt, string relativePath, long length, string sha256)
        {
            return Item(receipt, relativePath, length, sha256, FrameRepresentation.Observed);
        }

        //◆ The same accepted frame carried as an explicitly HELD image, so a case can observe that held
        //◆  provenance survives into the encoded presentation instead of being relabelled as newly observed.
        internal static FrameReference HeldFrame(long receipt, string relativePath, long length, string sha256)
        {
            return Item(receipt, relativePath, length, sha256, FrameRepresentation.Held);
        }

        private static FrameReference Item(long receipt, string relativePath, long length, string sha256,
            FrameRepresentation representation)
        {
            ObservationTime captured = Point(receipt);
            return new FrameReference("occ-" + receipt, relativePath, new ContentBinding(length, sha256),
                null, captured, captured, representation, 1);
        }

        internal static ObservationTime Point(long tick)
        {
            return new ObservationTime(Domain, true, tick + 33, tick, Disposition.Unavailable,
                default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
        }

        //◆ A window's own From/To bound exactly as FailureWindows.Derived builds it (SourceKnown=false,
        //◆  SourceTick literally 0, never a meaningful source time): the real shape a receipt-axis predicate
        //◆  or the timeline's own splitting must compare on ReceiptTick alone.
        internal static ObservationTime DerivedPoint(long tick)
        {
            return new ObservationTime(Domain, false, 0, tick, Disposition.Unavailable,
                default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
        }
    }
}
