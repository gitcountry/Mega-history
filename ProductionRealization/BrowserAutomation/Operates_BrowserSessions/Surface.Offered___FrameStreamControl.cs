//◆ Scope: Deliver bounded browser frames to the capture sink supplied by its owner.
using System.Threading;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    public interface IFrameStreamControl
    {
        //◆ StartFrames [REQ-027, REQ-007]
        //◆ Duty:
        //◆   Actor:      Frame stream
        //◆   Do:         Bind this execution and its sink, start delivery, then open ingress. Enforce byte and
        //◆               dimension bounds before delivery.
        //◆ BoundInference:
        //◆   From:       Bound but ingress not open
        //◆   Warrants:   The subscription reads NotConfigured and enqueue answers NotStarted. A delivery-start failure
        //◆               keeps the binding closed, and its owner records that failure. Retirement closes without
        //◆               invented loss or mark. No usable bounds or active configuration are established.
        FrameControlAnswer StartFrames(StartFramesRequest request, IFrameSink sink, CancellationToken cancellation);

        //◆ BoundInference:
        //◆   From:       ReadAdmission for the once-bound execution.
        //◆   Warrants:   One atomic snapshot of the admitted sequence and whether an arrival, waiting candidate or
        //◆               decode can still produce an unnumbered image. After Retired it is immutable and not pending.
        //◆               Never-bound or different binding answers zero and not pending.
        //◆   LeavesOpen: Provider quiescence, source loss and an observation in the same clock tick as the window end.
        //◆   LeavesOpen: Whether future frames will be admitted.
        //◆ Duty:
        //◆   Actor:      Capture
        //◆   Do:         Read at or after each observed ending in the same clock domain. Re-read after actual
        //◆               retirement before fixing terminal window and still membership.
        FrameAdmissionSnapshot ReadAdmission(ExecutionBinding binding);

        //◆ BoundInference:
        //◆   From:       True for the exact active binding.
        //◆   Warrants:   The earliest comparable frame or loss point known so far. Null means no such activity
        //◆               has reached ingress. False leaves the beginning unestablished.
        bool TryReadFirstFrameActivity(ExecutionBinding binding, out ObservationTime first);

        //◆ RetireFrames [REQ-027, REQ-047]
        //◆ Precondition:
        //◆   Requires:   Once bound, name that binding: ExecutionId ignores ASCII case, Root identity and ActivationId
        //◆               are exact. Foreign bindings throw before any change. A never-bound stream accepts any
        //◆               well-formed binding.
        //◆   By:         Caller
        //◆ Duty:
        //◆   Actor:      Frame stream
        //◆   Do:         Latch the first cutoff and refuse new subscriptions. Request retirement and return standing
        //◆               without waiting for callbacks, reservations, delivery or sink calls. No cut or withdrawal can
        //◆               cancel owned retirement. Once reservations and callbacks join, close the queue and request
        //◆               delivery stop. Drain each admitted sequence before joining.
        //◆ Duty:
        //◆   Actor:      Capture
        //◆   Do:         Request retirement before browser teardown. The first cutoff normally comes from early
        //◆               source stop. Only an approved failure tail can extend it to the actual frame stop.
        //◆               Exclude frames beyond their window or cutoff by represented sample point.
        //◆ BoundInference:
        //◆   From:       Retired
        //◆   Warrants:   Provider work and delivery joined. Carries final typed losses; no later sink call. A provider
        //◆               already retired counts toward the join.
        //◆ BoundInference:
        //◆   From:       Owed
        //◆   Warrants:   The pending stage is Callbacks or Delivery.
        //◆ Invariant:    The cutoff rejects newly arriving trailing or unordered samples and preserves already admitted
        //◆               sequences and their mark. A frame admitted before a past-dated cutoff may still drain.
        //◆               Consumer/Pair membership proof remains owed.
        FrameRetireAnswer RetireFrames(RetireFramesRequest request);
    }

    //◆ Invariant:    The stream calls its supplied consumer after StartFrames and before Retired, one offer at a time
    //◆               without re-entry.
    public interface IFrameSink
    {
        //◆ BoundInference:
        //◆   From:       Accepted
        //◆   Warrants:   The consumer established retention.
        //◆ BoundInference:
        //◆   From:       OverBound
        //◆   Warrants:   Consumer admission or capacity limit.
        //◆ BoundInference:
        //◆   From:       Unavailable
        //◆   Warrants:   Failed or unestablished retention. The consumer’s TemporaryStorage summary records its cause.
        //◆ Invariant:    Late native writes cannot change a returned refusal into acceptance. The stream offers each
        //◆               admitted sequence once; a refusal creates no second ingress or delivery loss.
        SinkAnswer Offer(FrameOffer offer);
    }
}
