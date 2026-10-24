// ◆ The protection of a command's frames: begun for one execution with its frozen terms, opened, narrowed to a window
//   and ended only by the capture lifecycle.
namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    // [Constraint] Precondition: CaptureLifecycle alone calls these; Submits_CapturedEvidence never ends a protection.
    // [Constraint] Protocol: Begin(scope) once, before StartFrames hands this buffer to Operates_BrowserSessions as the
    //   sink: it fixes the exact execution, the frozen CaptureTerms and the live grant under which every temporary file
    //   operation holds an Enforces_SingleExecutionWriter write tail. Offers for another execution, or before Begin,
    //   are counted discards.
    // [Constraint] Protocol: one protection per admitted command: Open (from the line's arrival minus the lead-in,
    //   capped) -> Windowed -> ended exactly once: Released (success, or effect never authorized); Transferred
    //   (delivery Established); Abandoned (definitive refusal, never submitted, or displacement); Unresolved (delivery
    //   still unknown when the producer retired: no outcome is claimed). A pending still selection permits neither
    //   narrowing nor End; submission owns selected still bytes before narrowing. An Owed window delivery ends nothing
    //   before the producer retirement.
    // [Constraint] Bound: Protect respects the frozen byte, window and frame bounds and REQ-045 priority. A Required
    //   protection may displace Optional ones (returned in Displaced, already ended Abandoned); an Optional one, or a
    //   Required one when only Required protections hold the space, answers OverBound. Protected frames are never
    //   evicted to make room.
    // [Constraint] Lifetime: a frame stays while any protection that covers it has not ended or a Read of it is in
    //   progress. Ending one protection makes evictable, or deletes, only frames no other un-ended protection covers.
    //   Every temporary write and deletion holds a write tail until its native call returns, so Release cannot complete
    //   while one still acts.
    public interface IFrameProtection
    {
        BufferBegin Begin(CaptureScope scope);
        ProtectionAnswer Protect(FrameProtectionRequest request);
        ProtectionAnswer NarrowToWindow(FrameProtection protection, FrameWindow window, long admittedThrough);
        ProtectionEndAnswer End(FrameProtection protection, ProtectionEnd end);
        BufferOccupancy Occupancy();
        System.Collections.Immutable.ImmutableArray<Mega.BrowserAutomation.Operates_BrowserSessions.FrameLoss> Losses();

        // [Constraint] Precondition: at retirement, after the producer is retired and every protection ended. Deletes
        //   this execution's remaining temporary files and its directory. FailedDeferred: deletions whose native calls
        //   returned failure; safe to leave to the later writer's cleanup, release proceeds. Unfinished: native calls
        //   that have not returned keep their write tails, so Enforces_SingleExecutionWriter's Release answers Owed
        //   until they join; nothing is deferred while still acting.
        BufferFinish Finish(Mega.SharedPrimitives.Calculates_MonotonicCuts.MonotonicCut cut, System.Threading.CancellationToken cancellation);
    }
}
