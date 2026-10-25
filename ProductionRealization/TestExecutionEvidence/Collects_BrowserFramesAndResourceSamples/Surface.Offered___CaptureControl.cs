// ◆ Live capture for one execution: start, command boundaries, closing order.
using System.Threading;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    // [Constraint] Precondition: StartCapture and RetireCapture are called only by the execution lifecycle owner under
    //   its single lifecycle attempt slot, held until every actual call returns (A32 included): neither overlaps itself
    //   or the other. RecordCommandBoundary may run concurrently with either; capture owns its admission and join.
    public interface ICaptureControl
    {
        // [Constraint] StartCapture [REQ-030, REQ-027, REQ-016]: Register the producer, start frames and the resource
        //   series before authentication; a failure to start is recorded degradation, never an automation failure:
        //   under a valid grant a registration, frame, series or provider fault answers Degraded with its owed stages,
        //   which are retried at later boundaries with the same derived producer identity (Existing if an earlier
        //   attempt had landed), never claiming acceptance that was not established; only a stale or foreign grant
        //   answers StaleAuthority or Refused; nothing starts twice. The series samples only within the first request's
        //   ExecutionCut, held for every retry, closing at its lapse or at RetireCapture's stop, whichever is first.
        CaptureAnswer StartCapture(StartCaptureRequest request, CancellationToken cancellation);

        // [Constraint] RecordCommandBoundary [REQ-027, REQ-045, REQ-040]: Protect frames from operation start minus the
        //   lead-in; retain them through any pending applicable verification still; after its submission settles or
        //   owns the immutable bytes, release on success; on failure close a clamped window with no trailing frames and
        //   keep it protected until its delivery is established or definitively refused; waits for evidence only within
        //   the boundary call's cut, except that a store call already inside native work can return late (A32), never
        //   abandoned.
        BoundaryAnswer RecordCommandBoundary(BoundaryRequest request, CancellationToken cancellation);

        // [Constraint] RetireCapture [REQ-017, REQ-047, REQ-016]: Close boundary admission, request both source stops,
        //   join already-admitted boundary calls and sources, then end or window every remaining open protection,
        //   re-drive each pending boundary still-before-window after the source joins, give each owed window one last
        //   delivery attempt within the cut (never waiting for evidence recovery), retire the producer with the final
        //   gaps, and only after that fence end each window whose delivery is still unknown as Unresolved (never
        //   claimed refused or abandoned; the inventory's record decides what was accepted), then finish the temporary
        //   buffer; answer Owed only for a stage that must be joined or established first, and resume from current
        //   standing when called again.
        RetireCaptureAnswer RetireCapture(RetireCaptureRequest request, CancellationToken cancellation);
    }
}
