//◆ Deliver bounded browser frames to the capture sink supplied by its owner.
//◆ Best-known arts: bounded producer/consumer flow; ownership transfer.
//◇ Minimal sufficiency: one stream discloses loss without a frame-message bus.
using System.Threading;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    public interface IFrameStreamControl
    {
        //◆ StartFrames [REQ-027, REQ-007]: Bind the sink for this execution and deliver bounded frames to
        //◆  it until retired; enforce bytes and dimensions before delivery.
        //◆ This call binds before it activates ingress, so between the two Read already answers Active while
        //◆  Enqueue still answers NotStarted. In the shipping order its caller starts capture at activation
        //◆  acknowledgement, before any authored line runs, and only a Started answer follows activation - so an
        //◆  authored session's own provider ask cannot fall inside that window. That is a composition ordering
        //◆  property of this stream's caller, which this unit neither enforces nor observes, and no test here
        //◆  exercises it.
        FrameControlAnswer StartFrames(StartFramesRequest request, IFrameSink sink, CancellationToken cancellation);

        //◆ the exact once-bound execution's nonblocking admitted JPEG sequence, retained after RetireFrames
        //◆  as its immutable FINAL mark and returned unchanged on later reads/retries. Capture may decide a terminal
        //◆  window/still snapshot only after that join. Only a never-bound stream or a different binding answers 0;
        //◆  retiring never clears/relabels the mark. Before retirement this finite mark neither predicts future
        //◆  admission nor proves coverage/provider quiescence; after retirement it retains membership, not an invented
        //◆  source timestamp.
        long ReadAdmitted(Mega.SharedPrimitives.Identifies_ExecutionSources.ExecutionBinding binding);

        //◆ RetireFrames [REQ-027, REQ-047]: a nonblocking request and status. The first call latches the
        //◆  cutoff (the first latched holds), refuses new subscriptions and marks retirement requested, then returns at
        //◆  once with current standing; it never waits for a provider reservation, callback, delivery or sink call, and
        //◆  no cut or token can skip or cancel it. Progress belongs to the stream's own owners: when the last provider
        //◆  reservation ends, the stream closes its queue and requests the delivery activity's stop, which drains every
        //◆  frame admitted before that close and ends itself. A later call answers Retired with the final typed loss
        //◆  summaries once delivery is joined, otherwise Owed with the stage (Callbacks or Delivery). Capture requests
        //◆  it at its early source stop, possibly before RetireBrowser and before any terminal, and re-reads it later;
        //◆  a stream whose provider RetireBrowser already ended reaches Retired from that actual end, not a failure.
        //◆  Cutoff scope: after the latch, ingress refuses newly arriving trailing or unordered samples, while every
        //◆  Sequence admitted before it still drains to the sink, so a sample after a past-dated cutoff may be
        //◆  delivered and the published mark is never lowered. The consumer's snapshot/window membership excludes
        //◆  trailing frames by its frozen cutoff/end and the represented sample point (an owed consumer/Pair proof).
        //◆  No sink call follows an actual Retired and no footage is invented.
        //◆ Precondition: once the stream is bound, the request names that execution binding (ExecutionId
        //◆  ignoring ASCII letter case, Root identity and ActivationId exact); another is refused with an
        //◆  ArgumentException before anything is latched, stopped or changed. A never-bound stream retires for any
        //◆  well-formed binding, with its real state and mark.
        FrameRetireAnswer RetireFrames(RetireFramesRequest request);
    }

    //◆ Implemented by the consumer and supplied through StartFrames; called only between StartFrames and a
    //◆  Retired answer, never re-entrantly.
    public interface IFrameSink
    {
        //◆ Accepted only once the promised retention of this offer is established. OverBound: the
        //◆  consumer's capacity/admission bound only. Unavailable: storage retention failed or remains unestablished;
        //◆  its actual cause is in the consumer's TemporaryStorage loss summary. A late native write never turns an
        //◆  already returned non-retention into acceptance. The stream records none of these answers as an ingress or
        //◆  delivery loss and still offers each queued Sequence once.
        SinkAnswer Offer(FrameOffer offer);
    }
}
