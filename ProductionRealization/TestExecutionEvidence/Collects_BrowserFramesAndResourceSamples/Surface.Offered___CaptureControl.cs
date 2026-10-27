// ◆ Live capture for one execution: start, command boundaries, closing order.
using System.Threading;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    // [Constraint] Precondition: StartCapture and RetireCapture are called only by the execution lifecycle owner under
    //   its single lifecycle attempt slot, held until every actual call returns (A32 included): neither overlaps itself
    //   or the other. RecordCommandBoundary may run concurrently with either; capture owns its admission and join.
    //   StopCaptureSources is called by the execution lifecycle owner at its normal end, deadline, loss election or
    //   runner loss without that slot, concurrently with any call here (one still acting included); it is a
    //   nonblocking request and status and never waits for one.
    public interface ICaptureControl
    {
        // [Constraint] StartCapture [REQ-030, REQ-027, REQ-016]: Register each applicable producer independently (the
        //   ResourceSeries producer always, the BrowserFrames producer only when media is requested), start frames and
        //   the resource series before authentication; the startup registration step is established only when every
        //   applicable registration is, while each one's own owed standing stays with submission. A failure to start
        //   is recorded degradation, never an automation failure: under a valid grant a registration, frame, series or
        //   provider fault answers Degraded with its owed stages, which are retried at later boundaries with the same
        //   derived producer identities and the one original execution cut (Existing if an earlier attempt had
        //   landed; no second sampling loop or frame start), never claiming acceptance that was not established; only
        //   a stale or foreign grant answers StaleAuthority or Refused; nothing starts twice. The series samples only
        //   within the first request's ExecutionCut, held for every retry, closing at its lapse or at the source stop
        //   (StopCaptureSources or RetireCapture), whichever is first; a step still owed when the source cutoff is
        //   latched never starts. Definitive series closure without admitted activity is resolved Degraded rather
        //   than retried forever; it is not SeriesStarted and forms no late-start gap. Actual activity admission
        //   proves no sample or durability. Startup publication is atomic with the source cutoff: a late admitted
        //   resource is retained for cleanup, never published Started after that cutoff.
        CaptureAnswer StartCapture(StartCaptureRequest request, CancellationToken cancellation);

        // [Constraint] RecordCommandBoundary [REQ-027, REQ-045, REQ-040]: Protect frames from operation start minus the
        //   lead-in; retain them through any pending applicable verification still; after its submission settles or
        //   owns the immutable bytes, release on success; on failure close a clamped window with no trailing frames and
        //   keep it protected until its delivery is established or definitively refused; waits for evidence only within
        //   the boundary call's cut, except that a store call already inside native work can return late (A32), never
        //   abandoned.
        // [Constraint] Precondition: Every Start call issued for a command must have completed, normally or by
        //   exception, before an ending is issued for that command; no further Start may be issued for that same
        //   CommandReference after its first ending.
        BoundaryAnswer RecordCommandBoundary(BoundaryRequest request, CancellationToken cancellation);

        // [Constraint] StopCaptureSources [REQ-016, REQ-027, REQ-047]: The early source stop, a nonblocking request and
        //   status. Latch the exact source cutoff once (a retry or a later RetireCapture never moves it), close new
        //   protection and source admission, and request the series stop and RetireFrames(cutoff) before returning,
        //   only through their nonblocking request/status operations (ISeriesControl.Stop and
        //   IFrameStreamControl.RetireFrames), so it never waits for their joins, a sample read, a provider callback,
        //   an acting call, storage or the lifecycle attempt slot, and no cut or token can skip it or cancel the owned
        //   cleanup; each source's own lifetime drives its progress. An already opened protection keeps its ending
        //   admission until RetireCapture: a late EndSucceeded, EndFailed or NotPerformed of admitted work is accepted
        //   with its own frozen endpoint, clamped to the cutoff. No frame or sample after the cutoff is admitted,
        //   nothing already accepted is erased, and an acting tick, callback or call is never counted joined. It needs
        //   no terminal, decides no protection and writes no storage. Stopped once both sources report joined;
        //   otherwise Owed with the stage.
        CaptureStopAnswer StopCaptureSources(StopCaptureSourcesRequest request);

        // [Constraint] RetireCapture [REQ-017, REQ-047, REQ-016]: Close boundary admission, request both source stops
        //   unless StopCaptureSources already did (its cutoff then holds), read both sources' joins from their
        //   nonblocking status (Owed with the stage while either is unjoined; never a waiting join), join
        //   already-admitted boundary calls, then end or window every remaining open protection (a window under the
        //   request's established terminal; with no terminal, Unresolved: never a success release or a terminal-derived
        //   window), re-drive each pending boundary still-before-window after the source joins, give each owed window
        //   one last delivery attempt within the cut (never waiting for evidence recovery), retire every applicable
        //   producer, each with its own final gaps (Owed(Producer) while any one's fence is unestablished, never
        //   Retired on one producer's answer), and only after the media fence end each window whose delivery is still
        //   unknown as Unresolved (never claimed refused or abandoned; the inventory's record decides what was
        //   accepted), then finish the temporary buffer; answer Owed only for a stage that must be joined or
        //   established first, and resume from current standing when called again. Physical retirement completes with
        //   or without a terminal and establishes no terminal, handoff or release.
        RetireCaptureAnswer RetireCapture(RetireCaptureRequest request, CancellationToken cancellation);
    }
}
