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

        // [Constraint] RetireFrames [REQ-027, REQ-047]: Latch the terminal cutoff, refuse new subscriptions, join
        //   provider reservations, callbacks and delivery, then expose final typed loss summaries. Owed remains while
        //   any of those can act. Capture requests it at its early source stop, possibly before RetireBrowser and
        //   before any terminal: the first cutoff latched holds, no frame after it is delivered, and a stream whose
        //   provider RetireBrowser already ended answers its join with that actual end, not a failure.
        FrameRetireAnswer RetireFrames(RetireFramesRequest request, CancellationToken cancellation);
    }

    // [Constraint] Implemented by the consumer and supplied through StartFrames; called only between StartFrames and a
    //   Retired answer, never re-entrantly.
    public interface IFrameSink
    {
        SinkAnswer Offer(FrameOffer offer);
    }
}
