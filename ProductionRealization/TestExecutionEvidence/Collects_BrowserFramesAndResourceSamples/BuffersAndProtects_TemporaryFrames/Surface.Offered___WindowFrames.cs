// ◆ Read-only access to a protected window's frames for delivery; changes no protection.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    public interface IWindowFrames
    {
        // [Constraint] Precondition: Submits_CapturedEvidence calls Read, for a protection CaptureLifecycle has
        //   narrowed to a window and not ended (and CaptureLifecycle for ReadStill only). Reports Missing by
        //   JobWindow.Missing's convention: each extent is a FrameWindow with this window's WindowId, Clamped false and
        //   that extent's From/To, never fabricated frames, an old image time or finer than observed precision. No
        //   count/cause/tag is added or encoded in WindowId or text.
        // [Constraint] Pending until the narrowed admission mark is processed, then the first established read freezes
        //   frame membership (sequences at/below that mark only) AND Missing for retries. Known eviction/never-stored
        //   envelopes describe only such members; Begin/no-footage extents follow their separate JobWindow.Missing
        //   rule; a broader fixed aggregate that may include above-mark/outside contributions yields unestablished,
        //   never known loss. A later admission, failure or held/old-source image changes neither snapshot. No
        //   cadence-derived gap or wait for a strictly later source image.
        FramesRead Read(FrameProtection window, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] Pending until admittedThrough is processed; the one buffered frame by its represented sample
        //   point at or nearest before at, or established empty, only on Read/PartiallyMissing.
        //   Unavailable/Expired/Cancelled establishes neither absence nor a selection. A held nearest-before frame
        //   remains valid. CaptureLifecycle calls before narrowing and keeps the original at/mark across retries and
        //   excludes sequences above it even with an older source time; selected immutable bytes transfer to submission
        //   within that call.
        FramesRead ReadStill(FrameProtection protection, Mega.SharedPrimitives.Derives_ObservationTiming.ObservationTime at, long admittedThrough, MonotonicCut cut, CancellationToken cancellation);
    }
}
