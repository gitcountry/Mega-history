// ◆ The frame queue of fixed capacity two, its bound, closed flag, discard counts and acting ingress callbacks (no I/O
//   under it).
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    // [Constraint] fixed two JPEG slots plus three fixed-size summaries: Provider Ordinary, Ingress Ordinary and
    //   Ingress Cutoff. UnorderedCutoff contributes only to Cutoff, never widens an earlier Full/Oversize loss
    //   envelope. Provider Apply IngressAnswer's classification/order. Degradation merges even when the JPEG queue is
    //   full and consumes no JPEG slot. Full/Oversize carry the represented sample point (FrameOffer.Source), not old
    //   image provenance; countless reports stay unknown. No loss record is emitted/recounted out of FIFO order: only
    //   the immutable final summaries travel in RetireFrames. Discarded also counts intentional closed offers and is
    //   NOT a loss count. A foreign execution/pre-bind offer is counted refusal only, never attributed to this run's
    //   coverage. Bind once for one execution. Each accepted JPEG gets the next admission Sequence. BeginClosing
    //   latches the terminal cutoff: no new subscription is admitted, but already-owned callbacks ordered at/before
    //   cutoff may still enqueue. Known after-cutoff represented frame samples are intentional closed, not losses;
    //   unordered ones are Cutoff facts. A provider report is excluded only by its complete wholly trailing LOSS
    //   extent; late/crossing/unknown reports retain their actual facts in Provider Ordinary. Notification
    //   receipt/source never decides report relevance. BeginSubscription reserves before SDK registration and refuses
    //   after closure; EndSubscription occurs only after all its setup/callbacks/disposal joined. Only with zero
    //   reservations and zero ingress callbacks may Close seal the queue, delivery drain/join and Losses become final.
    //   Never infer provider quiescence solely from ingress callback counts.
    internal sealed class FrameIngressQueue
    {
        internal const int Capacity = 2;
        internal bool Bind(string executionId, FrameBounds bounds) { throw new NotImplementedException(); }
        internal ImmutableArray<FrameLoss> Losses() { throw new NotImplementedException(); }
        // [Constraint] monotonic during this once-bound execution; Close/Stop/drain/retirement never clears it or the
        //   binding needed to read it. After Close it is the immutable final mark, still observable by late decisions.
        internal long Admitted { get { throw new NotImplementedException(); } }
        internal bool BeginSubscription() { throw new NotImplementedException(); }
        internal void EndSubscription() { throw new NotImplementedException(); }
        internal int SubscriptionsActing { get { throw new NotImplementedException(); } }
        internal void BeginClosing(ObservationTime cutoff) { throw new NotImplementedException(); }
        internal void EnterCallback() { throw new NotImplementedException(); }
        internal void ExitCallback() { throw new NotImplementedException(); }
        internal int CallbacksActing { get { throw new NotImplementedException(); } }
        internal IngressAnswer TryEnqueue(FrameEvent frame) { throw new NotImplementedException(); }
        internal bool TryTake(out QueuedFrame frame) { throw new NotImplementedException(); }
        internal void Close() { throw new NotImplementedException(); }
        internal long Discarded { get { throw new NotImplementedException(); } }
    }
}
