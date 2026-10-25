// ◆ Bounded frame delivery to a sink the consumer supplies.
using System.Threading;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    public interface IFrameStreamControl
    {
        // [Constraint] StartFrames [REQ-027, REQ-007]: Bind the sink for this execution and deliver bounded frames to
        //   it until retired; enforce bytes and dimensions before delivery.
        FrameControlAnswer StartFrames(StartFramesRequest request, IFrameSink sink, CancellationToken cancellation);

        // [Constraint] the exact once-bound execution's nonblocking admitted JPEG sequence, retained after RetireFrames
        //   as its immutable FINAL mark and returned unchanged on later reads/retries. Capture may decide a terminal
        //   window/still snapshot only after that join. Only a never-bound stream or a different binding answers0;
        //   retiring never clears/relabels the mark. Before retirement this finite mark neither predicts future
        //   admission nor proves coverage/provider quiescence; after retirement it retains membership, not an invented
        //   source timestamp.
        long ReadAdmitted(Mega.TestExecution.Enforces_SingleExecutionWriter.ExecutionBinding binding);

        // [Constraint] RetireFrames [REQ-027, REQ-047]: a nonblocking request and status. The first call latches the
        //   cutoff (the first latched holds), refuses new subscriptions and marks retirement requested, then returns at
        //   once with current standing; it never waits for a provider reservation, callback, delivery or sink call, and
        //   no cut or token can skip or cancel it. Progress belongs to the stream's own owners: when the last provider
        //   reservation ends, the stream closes its queue and requests the delivery activity's stop, which drains the
        //   frames admitted before the cutoff and ends itself. A later call answers Retired with the final typed loss
        //   summaries once delivery is joined, otherwise Owed with the stage (Callbacks or Delivery). Capture requests
        //   it at its early source stop, possibly before RetireBrowser and before any terminal, and re-reads it later;
        //   no frame after the cutoff is delivered, and a stream whose provider RetireBrowser already ended reaches
        //   Retired from that actual end, not a failure.
        FrameRetireAnswer RetireFrames(RetireFramesRequest request);
    }

    // [Constraint] Implemented by the consumer and supplied through StartFrames; called only between StartFrames and a
    //   Retired answer, never re-entrantly.
    public interface IFrameSink
    {
        // [Constraint] Accepted only once the promised retention of this offer is established. OverBound: the
        //   consumer's capacity/admission bound only. Unavailable: storage retention failed or remains unestablished;
        //   its actual cause is in the consumer's TemporaryStorage loss summary. A late native write never turns an
        //   already returned non-retention into acceptance. The stream records none of these answers as an ingress or
        //   delivery loss and still offers each queued Sequence once.
        SinkAnswer Offer(FrameOffer offer);
    }
}
