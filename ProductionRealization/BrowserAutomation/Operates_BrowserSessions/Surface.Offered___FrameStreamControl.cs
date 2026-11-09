//◆ Scope:        Deliver bounded browser frames to the capture sink supplied by its owner.
//◆ Best-known arts: bounded producer/consumer flow; ownership transfer.
//◇ Minimal sufficiency: one stream discloses loss without a frame-message bus.
using System.Threading;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    public interface IFrameStreamControl
    {
        //◆ StartFrames [REQ-027, REQ-007]
        //◆ Duty:
        //◆   Actor:      Frame stream
        //◆   Do:         Bind this execution and its sink, start delivery, then open ingress. Enforce byte and
        //◆               dimension bounds before delivery.
        //◆ Meaning:
        //◆   From:       Bound but ingress not open
        //◆   Warrants:   The subscription reads NotConfigured and enqueue answers NotStarted. A delivery-start failure
        //◆               keeps the binding closed to admission. The starting owner records the failure. Retirement
        //◆               closes it without an invented loss or mark.
        //◆   Excludes:   An active configuration or usable bounds.
        FrameControlAnswer StartFrames(StartFramesRequest request, IFrameSink sink, CancellationToken cancellation);

        //◆ Meaning:
        //◆   From:       ReadAdmitted for the once-bound execution
        //◆   Warrants:   The current admitted JPEG sequence. After Retired it is the immutable final mark. A
        //◆               never-bound stream or different binding answers zero.
        //◆   Excludes:   Future admission, coverage, provider quiescence, or source time.
        //◆ Duty:
        //◆   Actor:      Capture
        //◆   Do:         Wait for actual retirement before fixing terminal window and still membership.
        long ReadAdmitted(Mega.SharedPrimitives.Identifies_ExecutionSources.ExecutionBinding binding);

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
        //◆   Do:         Request retirement at early source stop, even before RetireBrowser or terminal, and reread
        //◆               standing later. Exclude trailing frames from frozen window or still membership using their
        //◆               represented sample point.
        //◆ Meaning:
        //◆   From:       Retired
        //◆   Warrants:   Provider work and delivery joined. Carries final typed losses; no later sink call. A provider
        //◆               already retired counts toward the join.
        //◆ Meaning:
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
        //◆ Meaning:
        //◆   From:       Accepted
        //◆   Warrants:   The consumer established retention.
        //◆ Meaning:
        //◆   From:       OverBound
        //◆   Warrants:   Consumer admission or capacity limit.
        //◆ Meaning:
        //◆   From:       Unavailable
        //◆   Warrants:   Failed or unestablished retention. The consumer’s TemporaryStorage summary records its cause.
        //◆ Invariant:    Late native writes cannot change a returned refusal into acceptance. The stream offers each
        //◆               admitted sequence once; a refusal creates no second ingress or delivery loss.
        SinkAnswer Offer(FrameOffer offer);
    }
}
