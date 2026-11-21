//◆ Scope: Composes the immutable accepted job, window and frame facts an encoder case addresses.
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
    //◆ Scope:
    //◆   Covers:     Compose immutable job values with product video terms and an authored capture profile.
    //◆   Excludes:   Writing source files. Actual bytes belong to the owned-roots arrangement.
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Give SourceTick a different value from ReceiptTick.
    //◇   Because:    The cases detect a body that uses the wrong time axis.
    internal static class EncodeJobsTestData
    {
        internal const string Domain = "mega-clock-encoder";

        internal static VideoSpecification ProductVideo()
        {
            return new VideoSpecification(960, 600, 4, 700000, 100663296L);
        }

        internal static CaptureTerms AuthoredCapture()
        {
            return new CaptureTerms(TimeSpan.FromMilliseconds(250), 1280, 800, 70, 196608L,
                TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), 404, 8, 4096, 805306368L, 2097152L,
                TimeSpan.FromSeconds(1), 13);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Carry every field but MaxJpegBytes from the same authored capture profile.
        //◇   Because:    A byte-bound-law case freezes its own job limit around one real image's own length; it must
        //◇               never duplicate or drift from the other frozen capture fields.
        internal static CaptureTerms AuthoredCaptureWithMaxJpegBytes(long maxJpegBytes)
        {
            CaptureTerms product = AuthoredCapture();
            return new CaptureTerms(product.FrameCadence, product.FrameWidth, product.FrameHeight,
                product.JpegQuality, maxJpegBytes, product.LeadIn, product.ActiveProtectionMaximum,
                product.MaxFramesPerWindow, product.MaxWindows, product.MaxExecutionFrames,
                product.EvidenceByteBound, product.RequiredReserveBytes, product.SampleCadence,
                product.MaxOwedRecords, product.FailureTail);
        }

        internal static EncodeJob Job(StorageRoot sourceRoot, string executionId, string activationId,
            string jobId, string attemptId, string scratchLocator, VideoSpecification specification,
            CaptureTerms capture, params WindowFact[] windows)
        {
            return Job(sourceRoot, executionId, activationId, jobId, attemptId, scratchLocator, specification,
                capture, ImmutableArray<MissingExtent>.Empty, windows);
        }

        //◆ BoundInference:
        //◆   From:       An attempt with authored Losses.
        //◆   Warrants:   A specimen for attempt-level loss rather than its window's own Missing extents.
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

        internal static WindowFact Window(string windowId, string executionId, long from, long to,
            params FrameReference[] frames)
        {
            return Window(windowId, executionId, from, to, ImmutableArray<MissingExtent>.Empty, frames);
        }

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

        internal static MissingExtent Gap(long from, long to)
        {
            return new MissingExtent(Point(from), Point(to), "authored missing extent");
        }

        internal static FrameReference Frame(long receipt, string relativePath, long length, string sha256)
        {
            return Item(receipt, relativePath, length, sha256, FrameRepresentation.Observed);
        }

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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Reconstruct the FailureWindows.Derived bound with SourceKnown false and SourceTick zero.
        //◇   Because:    It exercises the actual producer shape whose only meaningful comparison axis is ReceiptTick.
        internal static ObservationTime DerivedPoint(long tick)
        {
            return new ObservationTime(Domain, false, 0, tick, Disposition.Unavailable,
                default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
        }
    }
}
