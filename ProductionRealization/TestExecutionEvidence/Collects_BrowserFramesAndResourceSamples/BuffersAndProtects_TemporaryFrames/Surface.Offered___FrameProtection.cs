// ◆ The protection of a command's frames: begun for one execution with its frozen terms, opened, narrowed to a window
//   and ended only by the capture lifecycle.
namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    // [Constraint] Precondition: CaptureLifecycle alone calls these; Submits_CapturedEvidence never ends a protection.
    // [Constraint] Protocol: Begin(scope) once, before StartFrames hands this buffer to Operates_BrowserSessions as the
    //   sink: it fixes the exact execution, the frozen CaptureTerms and the live grant under which every temporary file
    //   operation holds an Enforces_SingleExecutionWriter write tail. Offers for another execution, or before Begin,
    //   are counted discards. A repeated Begin answers Existing only for the same fixed scope (FrameIdentity.SameScope:
    //   binding, grant and frozen terms, equal copies included); another binding answers OtherExecution; a changed or
    //   missing grant or terms for the same binding answers Unavailable and changes nothing. Protect and
    //   NarrowToWindow answer Refused, never OverBound or AlreadyEnded, for input they do not admit (ProtectionStatus).
    // [Constraint] Protocol: one protection per admitted command: Open (from the line's arrival minus the lead-in,
    //   capped) -> Windowed -> ended exactly once: Released (success, or effect never authorized); Transferred
    //   (delivery Established); Abandoned (definitive refusal, never submitted, or displacement); Unresolved (delivery
    //   still unknown when the producer retired: no outcome is claimed). A pending still selection permits neither
    //   narrowing nor End; submission owns selected still bytes before narrowing. An Owed window delivery ends nothing
    //   before the producer retirement.
    // [Constraint] Bound: terms.EvidenceByteBound and terms.MaxExecutionFrames bound this execution's whole temporary
    //   pool: every frame being written, stored or deleted and every file whose removal is unestablished. A protection
    //   covers at most terms.MaxFramesPerWindow frames, and un-ended protections plus untaken displaced ones number at
    //   most terms.MaxWindows for every new candidate, Required included. REQ-045 priority holds at Protect and at
    //   every arrival: only a frame some un-ended Required protection covers may spend terms.RequiredReserveBytes. An
    //   Optional Protect must fit the total pledged union (every frame any un-ended protection covers plus its own
    //   prospective claims, each file once) within terms.EvidenceByteBound less terms.RequiredReserveBytes, with no
    //   credit for frames a Required protection also covers, since it may outlive that protection. A Required
    //   protection, or a Required arrival when reclaiming unprotected frames does not suffice, may displace Open
    //   Optional protections (already ended Abandoned); never a Required, Windowed or read-pinned one, nor a
    //   still-acting reservation. An arrival no permitted reclaim and displacement can admit is OverBound with nothing
    //   deleted or displaced. Protected frames are never evicted to make room; a protection is bounded coverage, not
    //   a promise that every future frame fits.
    // [Constraint] Lifetime: a frame stays while any protection that covers it has not ended or a Read of it is in
    //   progress, until that read physically returns. Ending one protection makes evictable, or deletes, only frames
    //   no other un-ended protection covers. Every temporary write and deletion holds a write tail and its reservation
    //   until its native call returns and its file's disposition is established; that return itself advances the pool
    //   (a late write's own file is deleted), with no later caller needed. Release cannot complete while one acts.
    public interface IFrameProtection
    {
        BufferBegin Begin(CaptureScope scope);
        ProtectionAnswer Protect(FrameProtectionRequest request);
        // [Constraint] Precondition: `window` is this protection's established OnEnd window, inside From..From+Cap in
        //   From's clock domain. Windowed only then; any other window (outside, foreign-clock or unestablished) answers
        //   Open and changes nothing. A later call answers Windowed with the first window and mark. A handle this
        //   buffer did not issue (the very object; another buffer's equal Identity is not it) answers Refused with no
        //   protection, as End answers not ended and Read or ReadStill answer Unavailable.
        ProtectionAnswer NarrowToWindow(FrameProtection protection, FrameWindow window, long admittedThrough);
        ProtectionEndAnswer End(FrameProtection protection, ProtectionEnd end);
        BufferOccupancy Occupancy();

        // [Constraint] nonblocking: hands back, each once and in order, the protections displaced at frame arrivals
        //   since the last call (Protect's own Displaced are not repeated here). CaptureLifecycle takes them and
        //   records their abandoned uses and gaps before retirement; until taken each keeps occupying a window slot.
        // [Constraint] Precondition: CaptureLifecycle calls TakeDisplaced before each Protect attempt and owns or
        //   transfers every handle taken; dropping one never makes room. TakeDisplaced then Protect is not atomic: an
        //   arrival may refill the set in between, and the resulting OverBound is truthful, never a reason to retry
        //   without bound.
        System.Collections.Immutable.ImmutableArray<FrameProtection> TakeDisplaced();
        System.Collections.Immutable.ImmutableArray<Mega.BrowserAutomation.Operates_BrowserSessions.FrameLoss> Losses();

        // [Constraint] Precondition: at retirement, after the producer is retired and every protection ended. Deletes
        //   this execution's remaining temporary files and its directory. FailedDeferred: deletions whose native calls
        //   returned failure; safe to leave to the later writer's cleanup, release proceeds. Unfinished: native calls
        //   that have not returned keep their write tails, so Enforces_SingleExecutionWriter's Release answers Owed
        //   until they join; nothing is deferred while still acting.
        BufferFinish Finish(Mega.SharedPrimitives.Calculates_MonotonicCuts.MonotonicCut cut, System.Threading.CancellationToken cancellation);
    }
}
